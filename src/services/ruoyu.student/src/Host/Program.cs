using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Host.Services;
using Ruoyu.Study.Student.Host.Services.ImageUpload;
using Ruoyu.Study.Student.Service;

var builder = WebApplication.CreateBuilder(args);

var grpcPort = builder.Configuration.GetValue<int?>("Endpoints:Grpc") ?? 5005;

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(grpcPort, listenOptions =>
    {
        listenOptions.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http2;
    });
});

var connectionString = builder.Configuration.GetConnectionString("StudentDb");
var isPostgreSql = !string.IsNullOrWhiteSpace(connectionString)
    && (connectionString.Contains("Host=", StringComparison.OrdinalIgnoreCase)
        || connectionString.Contains("Server=", StringComparison.OrdinalIgnoreCase));
builder.Services.AddDbContext<StudentDbContext>(options =>
{
    if (isPostgreSql)
        options.UseNpgsql(connectionString);
    else
        options.UseSqlite(connectionString ?? "Data Source=data/sqlite/ruoyu_study_student.db");
});

var ossOptions = builder.Configuration.GetSection("Oss").Get<OssOptions>() ?? new OssOptions();
var useLocalOss = Environment.GetEnvironmentVariable("USE_LOCAL_OSS") == "1";
if (useLocalOss)
{
    var localPath = Environment.GetEnvironmentVariable("OSS_LOCAL_PATH") ?? "data/oss";
    builder.Services.AddSingleton<IOssService>(new LocalFileOssService(localPath));
}
else
{
    builder.Services.AddSingleton<IOssService>(new S3OssService(
        ossOptions.Endpoint, ossOptions.AccessKey, ossOptions.SecretKey, ossOptions.BucketName,
        new[] { "uploads/", "mistakes/" }, ossOptions.PublicEndpoint));
}

builder.Services.AddScoped<IStudentProfileRepository, StudentProfileRepository>();
builder.Services.AddScoped<IStudentUserMappingRepository, StudentUserMappingRepository>();
builder.Services.AddScoped<IStudentOpenSubjectRepository, StudentOpenSubjectRepository>();
builder.Services.AddScoped<IImageUploadRecordRepository, ImageUploadRecordRepository>();
builder.Services.AddScoped<IImageFingerprintRepository, ImageFingerprintRepository>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

builder.Services.AddScoped<StudentProfileDomainService>();
builder.Services.AddScoped<StudentUserMappingDomainService>();
builder.Services.AddScoped<StudentOpenSubjectDomainService>();
builder.Services.AddScoped<ImageUploadDomainService>();

builder.Services.AddSingleton<IUploadAnalysisQueue, UploadAnalysisQueue>();
builder.Services.AddScoped<IImageClassifier, SimpleImageClassifier>();

if (isPostgreSql)
{
    builder.Services.AddHostedService<ImageClassificationWorker>();
}

builder.Services.AddGrpc(options =>
{
    options.MaxReceiveMessageSize = 100 * 1024 * 1024;
    options.MaxSendMessageSize = 100 * 1024 * 1024;
});
builder.Services.AddGrpcHealthChecks();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<StudentDbContext>("studentdb");

if (isPostgreSql)
{
    builder.Services.Configure<FingerprintCleanupOptions>(
        builder.Configuration.GetSection("FingerprintCleanup"));
    builder.Services.AddHostedService<FingerprintCleanupWorker>();
}

// Image fingerprint lazy-validation prefixes (uploads/ + mistakes/)
builder.Services.Configure<ImageFingerprintOptions>(
    builder.Configuration.GetSection("ImageFingerprint"));

var app = builder.Build();

app.Logger.LogInformation("Student Learning Service starting");
app.Logger.LogInformation("Endpoints: gRPC={GrpcPort}", grpcPort);
if (isPostgreSql && !string.IsNullOrEmpty(connectionString))
{
    var csb = new DbConnectionStringBuilder { ConnectionString = connectionString };
    app.Logger.LogInformation("Database: PostgreSQL {Host}:{Port}/{Database}", csb["Host"], csb.TryGetValue("Port", out var dbPort) ? dbPort : "5432", csb["Database"]);
}
else
{
    app.Logger.LogInformation("Database: SQLite");
}
app.Logger.LogInformation("OSS: {OssType}", useLocalOss ? "local" : $"{ossOptions.Endpoint}/{ossOptions.BucketName}");

app.Logger.LogInformation("VL Analyzer: Moved to Mistake service (Student uses simple classification only)");
app.Logger.LogInformation("ImageClassificationWorker: Enabled={Enabled}", isPostgreSql);
app.Logger.LogInformation("FingerprintCleanupWorker: Enabled={Enabled}", isPostgreSql);

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
    var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
    await DatabaseInitializer.InitializeAsync(dbContext, loggerFactory);
}

app.MapGrpcService<StudentLearningServiceImpl>();
app.MapGrpcHealthChecksService();

app.MapGet("/", () => "Student Learning gRPC Service is running.");

// 一次性迁移清理：删除 uploads/thumbnails/ 下的旧缩略图
// 此逻辑为一次性迁移清理，后续版本可删除
using (var scope = app.Services.CreateScope())
{
    var ossService = scope.ServiceProvider.GetRequiredService<IOssService>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    try
    {
        var oldThumbnails = await ossService.ListObjectsAsync("uploads/thumbnails/");
        if (oldThumbnails.Count == 0)
        {
            logger.LogInformation("No old thumbnails under uploads/thumbnails/ to clean up");
        }
        else
        {
            logger.LogInformation("Cleaning up {Count} old thumbnails under uploads/thumbnails/", oldThumbnails.Count);
            var deletedCount = 0;
            long totalSize = 0;
            foreach (var obj in oldThumbnails)
            {
                totalSize += obj.Size;
                if (await ossService.DeleteAsync(obj.ObjectPath))
                    deletedCount++;
            }
            logger.LogInformation("Old thumbnail cleanup complete: deleted {Deleted}/{Total} files, total size {SizeMB:F2} MB",
                deletedCount, oldThumbnails.Count, totalSize / (1024.0 * 1024.0));
        }
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Failed to clean up old thumbnails, continuing startup");
    }
}

app.Run();
