using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Homework.Database;
using Ruoyu.Study.Homework.Database.Repositories;
using Ruoyu.Study.Homework.Domain.Repositories;
using Ruoyu.Study.Homework.Domain.Services;
using Ruoyu.Study.Homework.Service;
using Ruoyu.Study.Consul.Shared;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddRuoyuConsulConfiguration(builder.Configuration);

// ========== Serilog (Console + Grafana Loki) ==========
builder.Configuration.AddRuoyuLokiSink();
builder.Host.UseRuoyuSerilog("Ruoyu.Study.Homework");

var consulOptions = RuoyuConsulOptions.Bind(builder.Configuration);
var consulRuntimeState = RuoyuConsulRuntimeState.Instance;

// HTTP listen port is hardcoded to 5009 (not configurable via Endpoints:Http).
// host port mapping is controlled by start.sh: -p ${Port}:5009.
const int httpPort = 5009;

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(httpPort, listenOptions =>
    {
        listenOptions.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http1;
    });
});

var connectionString = SharedPostgreSqlConnectionStringFactory.BuildOrFallback(
    builder.Configuration,
    builder.Configuration.GetConnectionString("Default"));
builder.Services.AddDbContext<HomeworkDbContext>(options =>
{
    options.UseNpgsql(connectionString);
});

builder.Services.AddScoped<IHomeworkRepository, HomeworkRepository>();
builder.Services.AddScoped<IHomeworkDetailRepository, HomeworkDetailRepository>();
builder.Services.AddScoped<IHomeworkProcessLogRepository, HomeworkProcessLogRepository>();
builder.Services.AddScoped<IHomeworkDailySubmissionRepository, HomeworkDailySubmissionRepository>();
builder.Services.AddScoped<IHomeworkAnnotationRepository, HomeworkAnnotationRepository>();
builder.Services.AddScoped<IHomeworkAttachmentRepository, HomeworkAttachmentRepository>();
builder.Services.AddHttpClient<IHomeworkImageCleaner, HomeworkImageCleaner>(client =>
{
    client.BaseAddress = new Uri((builder.Configuration["StudentService:Url"] ?? "http://localhost:5005").TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(10);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
builder.Services.AddHostedService<Ruoyu.Study.Homework.Host.HomeworkImageCleanupWorker>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<HomeworkDomainService>();

// The BFF is the user authentication and authorization boundary. This internal service trusts
// canonical identifiers injected into request bodies and queries and does not parse user JWTs.


var app = builder.Build();

app.Logger.LogInformation("Homework Service starting");
app.Logger.LogInformation("Endpoints: HTTP={HttpPort}", httpPort);
app.Logger.LogInformation(
    "Consul startup diagnostics: Address={Address}, Token={Token}, Source={Source}, KeyCount={KeyCount}, Prefixes={Prefixes}, LastError={LastError}",
    $"{consulOptions.Host}:{consulOptions.Port}",
    StartupDiagnosticsFormatter.MaskSecret(consulOptions.Token),
    consulRuntimeState.Source,
    consulRuntimeState.KeyCount,
    StartupDiagnosticsFormatter.SummarizePrefixes(consulRuntimeState.LoadedPrefixes),
    StartupDiagnosticsFormatter.SummarizeError(consulRuntimeState.LastError));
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
    var dbContext = scope.ServiceProvider.GetRequiredService<HomeworkDbContext>();
    var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
    await DatabaseInitializer.InitializeAsync(dbContext, loggerFactory);
}

app.UseAuthentication();
app.UseAuthorization();

app.MapNormalHttpEndpoints();
app.MapPeriodicCheckInEndpoints();
app.MapVocabularyPlanEndpoints();
app.MapGet("/", () => "Homework WebAPI host is running.").AllowAnonymous();


app.Run();
