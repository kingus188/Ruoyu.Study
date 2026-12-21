using Ruoyu.Study.PortalAuthBff.Shared.OpenAgent;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions;
using Ruoyu.Study.AdminConsole;
using Ruoyu.Study.LoginQuotes;
using Ruoyu.Study.PortalAuthBff.Shared.Emenda;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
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
using TeacherWebApi.Database;
using TeacherWebApi.Services;
using TeacherWebApi.Subjects;

var builder = WebApplication.CreateBuilder(args);

// ========== Consul Configuration Source ==========
builder.Configuration.AddRuoyuConsulConfiguration(builder.Configuration);
var consulOptions = RuoyuConsulOptions.Bind(builder.Configuration);
var consulRuntimeState = RuoyuConsulRuntimeState.Instance;

// ========== Serilog (Console + Grafana Loki) ==========
builder.Configuration.AddRuoyuLokiSink();
builder.Host.UseRuoyuSerilog("Ruoyu.Study.TeacherPortal");

var appId = builder.Configuration["IdentityService:AppId"];
var appSecret = builder.Configuration["IdentityService:AppSecret"];
if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(appSecret))
{
    throw new InvalidOperationException(
        "IdentityService:AppId and IdentityService:AppSecret must be configured. " +
        "Register an app in Identity service and set these values before starting.");
}

builder.Services.AddRuoyuJwtBearer(builder.Configuration, builder.Environment);
// Administration console (ADR-0030): SignaCore administrators, under the Portal's /teacher prefix.
builder.Services.AddAdminConsole(builder.Configuration, TeacherPortalConsole.Portal);
// Sign-in page lines: this Portal's own pool and the optional AI provider (LoginQuoteAi).
builder.Services.AddLoginQuotes<TeacherDbContext>(builder.Configuration, LoginQuoteAudience.Teachers);
builder.Services.AddHttpClient<ConsoleMistakeAdminClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["MistakeService:Url"] ?? "http://localhost:5007");
    client.Timeout = TimeSpan.FromSeconds(20);
}).AddMistakeApiKey(builder.Configuration["MistakeService:ApiKey"]);
builder.Services.AddHttpClient<ConsoleStudentDirectory>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["StudentService:Url"] ?? "http://localhost:5005");
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5174"];
        policy.WithOrigins(origins)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var connectionString = SharedPostgreSqlConnectionStringFactory.BuildOrFallback(
    builder.Configuration,
    builder.Configuration.GetConnectionString("Default"));
builder.Services.AddDbContext<TeacherDbContext>(options =>
{
    options.UseNpgsql(connectionString);
});

builder.Services.AddStudentHttpClient(builder.Configuration["StudentService:Url"] ?? "http://localhost:5005");

builder.Services.AddMistakeHttpClient(
    builder.Configuration["MistakeService:Url"] ?? "http://localhost:5007",
    builder.Configuration["MistakeService:ApiKey"]);
builder.Services.AddEmendaHttpClient(builder.Configuration);
builder.Services.AddHttpClient<WorksheetPrintImageClient>(client => client.Timeout = TimeSpan.FromSeconds(180))
    .RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });

builder.Services.AddHttpClient("IdentityService", client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
}).SetHandlerLifetime(TimeSpan.FromMinutes(5));

// ========== Homework BFF 透传（5009） ==========
// BFF 是唯一鉴权边界：controller [Authorize] 拦截未认证请求，不透传 JWT 给 homework 服务。
// homework 服务信任 BFF，不做鉴权。teacherId 由 BFF 从 JWT claims 读取后注入 body。
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient("WorksheetCatalog", client =>
{
    if (Uri.TryCreate(builder.Configuration["WorksheetCatalog:Url"], UriKind.Absolute, out var uri)
        && !string.IsNullOrWhiteSpace(builder.Configuration["WorksheetCatalog:ReaderKey"]))
    {
        client.BaseAddress = new Uri(uri.ToString().TrimEnd('/') + "/internal/v1/worksheet-catalog/");
        client.DefaultRequestHeaders.Add("X-Worksheet-Reader", builder.Configuration["WorksheetCatalog:ReaderKey"]);
    }
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
Ruoyu.Study.MistakeBff.HttpClients.PracticeProxy.Register(builder.Services);
builder.Services.AddHttpClient("HomeworkService", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["HomeworkService:Url"] ?? "http://localhost:5009");
    client.DefaultRequestHeaders.Add("Accept", "application/json");
});
builder.Services.AddScoped<HomeworkProxyService>();

// ========== Vocabulary plan BFF（IKKT4Z，Student 服务词汇端点） ==========
// BFF 是唯一鉴权边界：教师身份、英语学科与管辖学生在 controller 内校验后注入可信 ID；
// Student 词汇端点为受信任内部调用（ADR-0002/ADR-0019），不透传用户 JWT。
builder.Services.AddHttpClient<VocabularyPlanProxyService>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["StudentService:Url"] ?? "http://localhost:5005");
    client.DefaultRequestHeaders.Add("Accept", "application/json");
});

builder.Services.AddSingleton<StudentStatisticsBudget>();
builder.Services.AddTransient<StudentStatisticsHandler>();
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddHttpClient<VocabularyStatisticsProxyService>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["StudentService:Url"] ?? "http://localhost:5005");
    client.DefaultRequestHeaders.Add("Accept", "application/json");
}).AddHttpMessageHandler<StudentStatisticsHandler>();
builder.Services.AddHttpClient<VocabularyNotebookProxyService>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["StudentService:Url"] ?? "http://localhost:5005");
    client.DefaultRequestHeaders.Add("Accept", "application/json");
});
// Photo import previews wait for StructaDoc recognition and Lexarbor lookup (ADR-0027).
builder.Services.AddHttpClient(VocabularyNotebookProxyService.PhotoClientName, client =>
{
    client.BaseAddress = new Uri(builder.Configuration["StudentService:Url"] ?? "http://localhost:5005");
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.Timeout = TimeSpan.FromSeconds(300);
});
builder.Services.AddScoped<TeacherVocabularyAuthorization>();
builder.Services.AddSingleton<VocabularyPhotoImportJobs>();
builder.Services.AddScoped<DailyRosterService>();

builder.Services.AddSingleton<TeacherDbService>();
builder.Services.AddSingleton<ISubjectResolver, TeacherSubjectResolver>();

// ========== Form / Memory Cache (for MistakeUploadBff.Shared) ==========
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 20 * 1024 * 1024;
});


// HTTP listen port is hardcoded to 5004 (not configurable via ASPNETCORE_URLS).
// host port mapping is controlled by start-api.sh: -p ${Port}:5004.
const int httpPort = 5004;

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
builder.Services.AddSingleton<IRoleStore, TeacherRoleStore>();

// Shared mistake review/upload controllers only require an authenticated user by default and all
// portals accept the same audience; require a verified staff member of this portal for them (IKMFVO).
builder.Services.AddPortalAgent();
builder.Services.AddPortalSessions(builder.Configuration);
builder.Services.AddControllers(options => options.AddStaffPortalAuthorization(
    typeof(MistakeReviewController).Assembly,
    typeof(UploadRecordController).Assembly));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Teacher Portal API", Version = "v1" });
});

builder.Services.AddScoped<Ruoyu.Study.PortalAuthBff.Shared.Services.ListeningCalendarProxy>();
builder.Services.AddHttpClient(Ruoyu.Study.PortalAuthBff.Shared.Services.ListeningCalendarProxy.ClientName, client =>
{
    client.BaseAddress = new Uri((builder.Configuration["StudentService:Url"] ?? "http://localhost:5005").TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(5);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false })
    .AddHttpMessageHandler<StudentStatisticsHandler>();

builder.Services.AddHttpClient("AnalysisArchive", client =>
{
    client.BaseAddress = new Uri((builder.Configuration["StudentService:Url"] ?? "http://localhost:5005").TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(25);
    client.MaxResponseContentBufferSize = 9 * 1024 * 1024;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false });

var app = builder.Build();
_ = app.Services.GetRequiredService<StudentStatisticsBudget>();
var identityTrust = app.Services
    .GetRequiredService<Microsoft.Extensions.Options.IOptions<IdentityAuthenticationOptions>>()
    .Value;

app.Logger.LogInformation("Teacher Portal starting");
app.Logger.LogInformation(
    "Identity trust: Authority={Authority}, Issuers={Issuers}, Audience={Audience}, RequireHttpsMetadata={RequireHttpsMetadata}",
    identityTrust.Authority,
    string.Join(",", identityTrust.GetValidIssuers()),
    identityTrust.Audience,
    identityTrust.RequireHttpsMetadata);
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

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
    if (db.Database.IsRelational())
    {
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        // A legacy database gets its migrations stamped without running; this recreates login_quote there.
        await DatabaseInitializer.InitializeAsync(db, loggerFactory, LoginQuoteModel.TableCreationSql);
        // Older EnsureCreated databases can have all migration IDs stamped without applying column changes.
        await db.Database.ExecuteSqlRawAsync("""
            DO $$
            BEGIN
                IF NOT EXISTS (SELECT FROM information_schema.columns WHERE table_schema = current_schema()
                               AND table_name = 'teacher_accounts' AND column_name = 'student_portal_enabled') THEN
                    ALTER TABLE teacher_accounts ADD COLUMN IF NOT EXISTS student_portal_enabled boolean NOT NULL DEFAULT false;
                END IF;
            END $$;
            """);
    }
    else
    {
        await db.Database.EnsureCreatedAsync();
    }
}

app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Teacher Portal API v1"));
}

app.UseEmendaNoStore();
app.UsePasswordChangeNoStore();
app.UseLoginOptionsNoStore();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/admin/textbook-audio"))
        context.Response.Headers.CacheControl = "no-store";
    await next();
});
app.UseAdminConsole();
app.UsePortalSessions();
app.UseAgentContext();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapAdminConsoleAuth();
app.MapLoginQuotes("/api/auth/login-quote", TeacherPortalConsole.Portal.ApiPrefix, AdminConsoleDefaults.PolicyName);

app.MapGet("/", () => "Teacher Portal WebApi is running.").AllowAnonymous();
app.MapGet("/health", () => Results.Ok("healthy")).AllowAnonymous();

app.Run();

// Make Program class public for integration tests (WebApplicationFactory<Program>)
public partial class Program;
