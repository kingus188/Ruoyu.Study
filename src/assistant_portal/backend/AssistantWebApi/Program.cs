using System.Data.Common;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Ruoyu.Study.Common.Database;
using Ruoyu.Study.Mistake.Contract.Protos;
using Ruoyu.Study.MistakeReviewBff.Shared;
using Ruoyu.Study.MistakeUploadBff.Shared;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Ruoyu.Study.Student.Contract.Protos;
using AssistantWebApi.Database;
using AssistantWebApi.Services;
using AssistantWebApi.Subjects;

AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

var builder = WebApplication.CreateBuilder(args);

var appId = builder.Configuration["IdentityService:AppId"];
var appSecret = builder.Configuration["IdentityService:AppSecret"];
if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(appSecret))
{
    throw new InvalidOperationException(
        "IdentityService:AppId and IdentityService:AppSecret must be configured. " +
        "Register an app in Identity service and set these values before starting.");
}

// ========== Authentication (JWT Bearer via Identity OIDC) ==========
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["IdentityService:Authority"];
        options.Audience = "QuantumZhou.microservices";
        options.RequireHttpsMetadata = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "QuantumZhou.Identity",
            ValidateAudience = true,
            ValidAudience = "QuantumZhou.microservices",
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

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

// ========== Database (AssistantDbContext: SQLite + PostgreSQL dual provider) ==========
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is required.");

var isPostgreSql = !string.IsNullOrWhiteSpace(connectionString)
    && (connectionString.Contains("Host=", StringComparison.OrdinalIgnoreCase)
        || connectionString.Contains("Server=", StringComparison.OrdinalIgnoreCase));
builder.Services.AddDbContext<AssistantDbContext>(options =>
{
    if (isPostgreSql)
        options.UseNpgsql(connectionString);
    else
        options.UseSqlite(connectionString ?? "Data Source=data/sqlite/ruoyu_assistant.db");
});

// ========== Identity HTTP Client ==========
builder.Services.AddHttpClient("IdentityService", (sp, client) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var authority = config["IdentityService:Authority"] ?? "http://localhost:5002";
    client.BaseAddress = new Uri(authority);
    client.Timeout = TimeSpan.FromSeconds(10);
    var logger = sp.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("Configuring Identity HTTP client: {Authority}", authority);
}).SetHandlerLifetime(TimeSpan.FromMinutes(5));

// ========== gRPC Clients (Student / Mistake) ==========
builder.Services.AddSingleton(sp =>
{
    var grpcUrl = builder.Configuration["StudentService:GrpcUrl"] ?? "http://localhost:5005";
    var logger = sp.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("Connecting to Student gRPC: {Url}", grpcUrl);

    var handler = new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromSeconds(5),
        MaxConnectionsPerServer = 10,
        PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        EnableMultipleHttp2Connections = true,
    };

    var channel = GrpcChannel.ForAddress(grpcUrl, new GrpcChannelOptions
    {
        HttpHandler = handler,
        MaxRetryAttempts = 3,
        MaxSendMessageSize = 100 * 1024 * 1024,
        MaxReceiveMessageSize = 100 * 1024 * 1024,
    });

    return new StudentLearningGrpcService.StudentLearningGrpcServiceClient(channel);
});

builder.Services.AddSingleton(sp =>
{
    var grpcUrl = builder.Configuration["MistakeService:GrpcUrl"] ?? "http://localhost:5006";
    var logger = sp.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("Connecting to Mistake gRPC: {Url}", grpcUrl);

    var handler = new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromSeconds(5),
        MaxConnectionsPerServer = 10,
        PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        EnableMultipleHttp2Connections = true,
    };

    var channel = GrpcChannel.ForAddress(grpcUrl, new GrpcChannelOptions
    {
        HttpHandler = handler,
        MaxRetryAttempts = 3,
        MaxSendMessageSize = 100 * 1024 * 1024,
        MaxReceiveMessageSize = 100 * 1024 * 1024,
    });

    return new MistakeGrpcService.MistakeGrpcServiceClient(channel);
});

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

builder.WebHost.ConfigureKestrel(options =>
{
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
    opts.Authority = builder.Configuration["IdentityService:Authority"] ?? "http://localhost:5002";
    opts.AppId = builder.Configuration["IdentityService:AppId"] ?? string.Empty;
    opts.AppSecret = builder.Configuration["IdentityService:AppSecret"] ?? string.Empty;
});
builder.Services.AddSingleton<IIdentitySmsService, IdentitySmsService>();
builder.Services.AddSingleton<IIdentityTokenExchange, IdentityTokenExchange>();
builder.Services.AddSingleton<IRoleStore, AssistantRoleStore>();

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Assistant Portal API", Version = "v1" });
});

var app = builder.Build();

app.Logger.LogInformation("Assistant Portal starting");
app.Logger.LogInformation("Listening: {Urls}", Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? "(default)");
if (isPostgreSql)
{
    var csb = new DbConnectionStringBuilder { ConnectionString = connectionString };
    app.Logger.LogInformation("Database: PostgreSQL {Host}:{Port}/{Database}", csb["Host"], csb.TryGetValue("Port", out var dbPort) ? dbPort : "5432", csb["Database"]);
}
else
{
    app.Logger.LogInformation("Database: SQLite");
}

// ========== Database Migration (DatabaseInitializer) ==========
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
    var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
    await DatabaseInitializer.InitializeAsync(db, loggerFactory);
}

app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Assistant Portal API v1"));
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/", () => "Assistant Portal WebApi is running.").AllowAnonymous();
app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTimeOffset.UtcNow })).AllowAnonymous();

app.Run();

// Make Program class public for integration tests (WebApplicationFactory<Program>)
public partial class Program;
