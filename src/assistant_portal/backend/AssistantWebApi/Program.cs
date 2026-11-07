using Ruoyu.Study.AdminConsole;
using Ruoyu.Study.LoginQuotes;
using Ruoyu.Study.PortalAuthBff.Shared;
using System.Data.Common;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Common.Authentication;
using Ruoyu.Study.Common.Database;
using Ruoyu.Study.Consul.Shared;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeReviewBff.Shared;
using Ruoyu.Study.MistakeUploadBff.Shared;
using Ruoyu.Study.PortalAuthBff.Shared.Authorization;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using AssistantWebApi.Database;
using AssistantWebApi.Services;
using AssistantWebApi.Subjects;

var builder = WebApplication.CreateBuilder(args);

// ========== Consul Configuration Source ==========
builder.Configuration.AddRuoyuConsulConfiguration(builder.Configuration);
var consulOptions = RuoyuConsulOptions.Bind(builder.Configuration);
var consulRuntimeState = RuoyuConsulRuntimeState.Instance;

// ========== Serilog (Console + Grafana Loki) ==========
builder.Configuration.AddRuoyuLokiSink();
builder.Host.UseRuoyuSerilog("Ruoyu.Study.AssistantPortal");

var appId = builder.Configuration["IdentityService:AppId"];
var appSecret = builder.Configuration["IdentityService:AppSecret"];
if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(appSecret))
{
    throw new InvalidOperationException(
        "IdentityService:AppId and IdentityService:AppSecret must be configured. " +
        "Register an app in Identity service and set these values before starting.");
}

// ========== Authentication (JWT Bearer via Identity OIDC) ==========
builder.Services.AddRuoyuJwtBearer(builder.Configuration, builder.Environment);
// Administration console (ADR-0030): SignaCore administrators, under the Portal's /assistant prefix.
builder.Services.AddAdminConsole(builder.Configuration, AssistantPortalConsole.Portal);
// Sign-in page lines: this Portal's own pool and the optional AI provider (LoginQuoteAi).
builder.Services.AddLoginQuotes<AssistantDbContext>(builder.Configuration, LoginQuoteAudience.Assistants);
// Controlled compatibility window: the admin management endpoints also accept
// tokens with the exact configured Admin AppId audience (IKJ8PJ). Other
// endpoints keep authenticating through the default shared-audience scheme.
builder.Services.AddRuoyuAdminAudienceJwtBearer(builder.Configuration);

// ========== CORS ==========
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5176"];
        policy.WithOrigins(origins)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// ========== Database (AssistantDbContext: PostgreSQL) ==========
var connectionString = SharedPostgreSqlConnectionStringFactory.BuildOrFallback(
    builder.Configuration,
    builder.Configuration.GetConnectionString("Default"));
builder.Services.AddDbContext<AssistantDbContext>(options =>
{
    options.UseNpgsql(connectionString);
});

// ========== Identity HTTP Client ==========
builder.Services.AddHttpClient("IdentityService", (sp, client) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var authority = config["IdentityService:Authority"]!;
    client.BaseAddress = new Uri(authority);
    client.Timeout = TimeSpan.FromSeconds(10);
    var logger = sp.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("Configuring Identity HTTP client: {Authority}", authority);
}).SetHandlerLifetime(TimeSpan.FromMinutes(5));

// ========== HTTP Clients (Student HTTP / Mistake HTTP) ==========
builder.Services.AddStudentHttpClient(builder.Configuration["StudentService:Url"] ?? "http://localhost:5005");

builder.Services.AddMistakeHttpClient(builder.Configuration["MistakeService:Url"] ?? "http://localhost:5007");

// ========== AssistantDbService (Singleton, CreateScope per call) + Subject Resolver ==========
builder.Services.AddSingleton<AssistantDbService>();
builder.Services.AddSingleton<ISubjectResolver, AssistantSubjectResolver>();

// ========== Form / Memory Cache (for MistakeUploadBff.Shared) ==========
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 20 * 1024 * 1024;
});

// In-process cache for upload-part SHA-256 passthrough (Plan C): key=stagingPath,
// TTL=1h. Shared by ImageUploadController and UploadRecordController so append-images
// can read hashes written by upload-part. Registered as Singleton by AddMemoryCache.
builder.Services.AddMemoryCache();

// HTTP listen port is hardcoded to 5021 (not configurable via ASPNETCORE_URLS).
// host port mapping is controlled by start-api.sh: -p ${HOST_PORT}:5021.
const int httpPort = 5021;

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(httpPort, listenOptions =>
    {
        listenOptions.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http1;
    });
    options.Limits.MaxRequestBodySize = 20 * 1024 * 1024;
});

// ========== PortalAuthBff.Shared (shared student fetcher + enum options) ==========
builder.Services.AddSingleton<IStudentInfoFetcher, StudentInfoFetcher>();
builder.Services.Configure<EnumOptionsSettings>(opts =>
{
    opts.IncludeClassifications = false;
    opts.UseFullGradeDisplayNames = false;
});

// ========== PortalAuthBff.Shared P1 (Identity SMS + token exchange + role store) ==========
builder.Services.Configure<IdentitySmsSettings>(opts =>
{
    opts.Authority = builder.Configuration["IdentityService:Authority"]!;
    opts.AppId = builder.Configuration["IdentityService:AppId"] ?? string.Empty;
    opts.AppSecret = builder.Configuration["IdentityService:AppSecret"] ?? string.Empty;
});
builder.Services.AddSingleton<IIdentitySmsService, IdentitySmsService>();
builder.Services.AddSingleton<IIdentityTokenExchange, IdentityTokenExchange>();
builder.Services.AddIdentityPasswordChange();
builder.Services.AddIdentityLoginOptions();
builder.Services.AddIdentitySmsActions();
builder.Services.AddSingleton<IRoleStore, AssistantRoleStore>();

// Shared mistake review/upload controllers only require an authenticated user by default and all
// portals accept the same audience; require a verified staff member of this portal for them (IKMFVO).
builder.Services.AddControllers(options => options.AddStaffPortalAuthorization(
    typeof(MistakeReviewController).Assembly,
    typeof(UploadRecordController).Assembly));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Assistant Portal API", Version = "v1" });
});

var app = builder.Build();
var identityTrust = app.Services
    .GetRequiredService<Microsoft.Extensions.Options.IOptions<IdentityAuthenticationOptions>>()
    .Value;

app.Logger.LogInformation("Assistant Portal starting");
app.Logger.LogInformation(
    "Identity trust: Authority={Authority}, Issuers={Issuers}, Audience={Audience}, RequireHttpsMetadata={RequireHttpsMetadata}, AdminAudienceConfigured={AdminAudienceConfigured}, AdminApiStrictAudience={AdminApiStrictAudience}",
    identityTrust.Authority,
    string.Join(",", identityTrust.GetValidIssuers()),
    identityTrust.Audience,
    identityTrust.RequireHttpsMetadata,
    identityTrust.GetAdminAudiences().Count > 0,
    identityTrust.AdminApiStrictAudience);
app.Logger.LogInformation(
    "Consul startup diagnostics: Address={Address}, Token={Token}, Source={Source}, KeyCount={KeyCount}, Prefixes={Prefixes}, LastError={LastError}",
    $"{consulOptions.Host}:{consulOptions.Port}",
    StartupDiagnosticsFormatter.MaskSecret(consulOptions.Token),
    consulRuntimeState.Source,
    consulRuntimeState.KeyCount,
    StartupDiagnosticsFormatter.SummarizePrefixes(consulRuntimeState.LoadedPrefixes),
    StartupDiagnosticsFormatter.SummarizeError(consulRuntimeState.LastError));
app.Logger.LogInformation("Listening: http://+:{Port}", httpPort);
if (!string.IsNullOrEmpty(connectionString))
{
    var csb = new DbConnectionStringBuilder { ConnectionString = connectionString };
    var pool = new Npgsql.NpgsqlConnectionStringBuilder(connectionString);
    app.Logger.LogInformation("Database pool: {Pool}", StartupDiagnosticsFormatter.SummarizePostgreSqlPool(
        pool.MaxPoolSize, pool.MinPoolSize, pool.ConnectionIdleLifetime, pool.ConnectionPruningInterval, pool.Timeout, pool.Pooling));
    app.Logger.LogInformation("Database: PostgreSQL {Host}:{Port}/{Database}", csb["Host"], csb.TryGetValue("Port", out var dbPort) ? dbPort : "5432", csb["Database"]);
}
app.Logger.LogInformation(
    "Effective configuration diagnostics: PostgreSqlHost={PostgreSqlHost}, PostgreSqlPort={PostgreSqlPort}, PostgreSqlUsername={PostgreSqlUsername}, PostgreSqlPassword={PostgreSqlPassword}, DatabaseName={DatabaseName}",
    StartupDiagnosticsFormatter.SummarizeValue(builder.Configuration["PostgreSql:Host"]),
    StartupDiagnosticsFormatter.SummarizeValue(builder.Configuration["PostgreSql:Port"]),
    StartupDiagnosticsFormatter.SummarizeValue(builder.Configuration["PostgreSql:Username"]),
    StartupDiagnosticsFormatter.SummarizePassword(builder.Configuration["PostgreSql:Password"]),
    StartupDiagnosticsFormatter.SummarizeValue(builder.Configuration["Database:Name"]));

// ========== Database Migration (DatabaseInitializer) ==========
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
    if (db.Database.IsRelational())
    {
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        // A legacy database gets its migrations stamped without running; this recreates login_quote there.
        await DatabaseInitializer.InitializeAsync(db, loggerFactory, LoginQuoteModel.TableCreationSql);
    }
    else
    {
        await db.Database.EnsureCreatedAsync();
    }
}

// Clean up deprecated assistant_students table (unified to student_user_mapping)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
    if (db.Database.IsRelational())
    {
        await db.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS assistant_students");
        app.Logger.LogInformation("Dropped deprecated assistant_students table");
    }
}

app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Assistant Portal API v1"));
}

app.UsePasswordChangeNoStore();
app.UseLoginOptionsNoStore();
app.UseAdminConsole();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapAdminConsoleAuth();
app.MapLoginQuotes("/api/auth/login-quote", AssistantPortalConsole.Portal.ApiPrefix, AdminConsoleDefaults.PolicyName);

app.MapGet("/", () => "Assistant Portal WebApi is running.").AllowAnonymous();
app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTimeOffset.UtcNow })).AllowAnonymous();

app.Run();

// Make Program class public for integration tests (WebApplicationFactory<Program>)
public partial class Program;
