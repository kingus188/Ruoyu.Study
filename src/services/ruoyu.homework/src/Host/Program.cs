using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Common.Authentication;
using Ruoyu.Study.Homework.Database;
using Ruoyu.Study.Homework.Database.Repositories;
using Ruoyu.Study.Homework.Domain.Repositories;
using Ruoyu.Study.Homework.Domain.Services;
using Ruoyu.Study.Homework.Service;

var builder = WebApplication.CreateBuilder(args);

var grpcPort = builder.Configuration.GetValue<int?>("Endpoints:Grpc") ?? 5008;
var httpPort = builder.Configuration.GetValue<int?>("Endpoints:Http") ?? 5009;

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(grpcPort, listenOptions =>
    {
        listenOptions.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http2;
    });

    options.ListenAnyIP(httpPort, listenOptions =>
    {
        listenOptions.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http1;
    });
});

builder.Services.AddGrpc(options =>
{
    options.MaxReceiveMessageSize = 100 * 1024 * 1024;
    options.MaxSendMessageSize = 100 * 1024 * 1024;
});
var connectionString = builder.Configuration.GetConnectionString("Default");
var isPostgreSql = !string.IsNullOrWhiteSpace(connectionString)
    && (connectionString.Contains("Host=", StringComparison.OrdinalIgnoreCase)
        || connectionString.Contains("Server=", StringComparison.OrdinalIgnoreCase));
builder.Services.AddDbContext<HomeworkDbContext>(options =>
{
    if (isPostgreSql)
        options.UseNpgsql(connectionString);
    else
        options.UseSqlite(connectionString ?? "Data Source=data/sqlite/ruoyu_study_homework.db");
});

builder.Services.AddScoped<IHomeworkRepository, HomeworkRepository>();
builder.Services.AddScoped<IHomeworkDetailRepository, HomeworkDetailRepository>();
builder.Services.AddScoped<IHomeworkProcessLogRepository, HomeworkProcessLogRepository>();
builder.Services.AddScoped<IHomeworkDailySubmissionRepository, HomeworkDailySubmissionRepository>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<HomeworkDomainService>();

// JWT 认证：复用 Ruoyu.Study.Common 的共享配置（OIDC discovery + JWKS）
builder.Services.AddRuoyuJwtBearer(builder.Configuration);

var app = builder.Build();

app.Logger.LogInformation("Homework Service starting");
app.Logger.LogInformation("Endpoints: gRPC={GrpcPort}, HTTP={HttpPort}", grpcPort, httpPort);
if (isPostgreSql && !string.IsNullOrEmpty(connectionString))
{
    var csb = new DbConnectionStringBuilder { ConnectionString = connectionString };
    app.Logger.LogInformation("Database: PostgreSQL {Host}:{Port}/{Database}", csb["Host"], csb.TryGetValue("Port", out var dbPort) ? dbPort : "5432", csb["Database"]);
}
else
{
    app.Logger.LogInformation("Database: SQLite");
}

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<HomeworkDbContext>();
    var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
    await DatabaseInitializer.InitializeAsync(dbContext, loggerFactory);
}

app.UseAuthentication();
app.UseAuthorization();

app.MapGrpcService<HomeworkServiceImpl>(); // deprecated: gRPC 迁移窗口期保留（ADR-003 C5）
app.MapNormalHttpEndpoints();
app.MapPeriodicCheckInEndpoints();
app.MapGet("/", () => "Homework gRPC host is running.");

app.Run();
