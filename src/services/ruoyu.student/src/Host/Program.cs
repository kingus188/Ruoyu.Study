using Ruoyu.Study.LoginQuotes;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Consul.Shared;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Host.Services;
using Ruoyu.Study.Student.Host.Services.ImageUpload;
using Ruoyu.Study.Student.Service;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddRuoyuConsulConfiguration(builder.Configuration);

// ========== Serilog (Console + Grafana Loki) ==========
builder.Configuration.AddRuoyuLokiSink();
builder.Host.UseRuoyuSerilog("Ruoyu.Study.Student");

var consulOptions = RuoyuConsulOptions.Bind(builder.Configuration);
var consulRuntimeState = RuoyuConsulRuntimeState.Instance;

// HTTP listen port is hardcoded to 5005 (not configurable via Endpoints:Http).
// host port mapping is controlled by start.sh: -p ${Port}:5005.
const int httpPort = 5005;

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(httpPort, listenOptions =>
    {
        listenOptions.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http1;
    });
});

builder.Services.AddMistakeIntegrationAuthentication(builder.Configuration);

var fallbackConnectionString = builder.Configuration.GetConnectionString("StudentDb");
var connectionString = SharedPostgreSqlConnectionStringFactory.BuildOrFallback(builder.Configuration, fallbackConnectionString);
builder.Services.AddDbContext<StudentDbContext>(options =>
{
    options.UseNpgsql(connectionString);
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
        ossOptions,
        new[] { "uploads/", "mistakes/" }));
}

builder.Services.AddScoped<IStudentProfileRepository, StudentProfileRepository>();
builder.Services.AddScoped<IStudentUserMappingRepository, StudentUserMappingRepository>();
builder.Services.AddScoped<IStudentOpenSubjectRepository, StudentOpenSubjectRepository>();
builder.Services.AddScoped<IImageUploadRecordRepository, ImageUploadRecordRepository>();
builder.Services.AddScoped<IImageFingerprintRepository, ImageFingerprintRepository>();
builder.Services.AddScoped<IUploadRecordRemovalTombstoneRepository, UploadRecordRemovalTombstoneRepository>();
builder.Services.AddScoped<IReturnedRecordOperationRepository, ReturnedRecordOperationRepository>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<ISourceObjectProtection, SourceObjectProtection>();
builder.Services.AddScoped<IUploadSourceSnapshotRepository, UploadSourceSnapshotRepository>();
builder.Services.AddScoped<ISourceHandoffRepository, SourceHandoffRepository>();
builder.Services.AddScoped<IMemoryCardRepository, MemoryCardRepository>();
builder.Services.AddScoped<IMemoryReviewLogRepository, MemoryReviewLogRepository>();
builder.Services.AddScoped<IVocabPlanRepository, VocabPlanRepository>();
builder.Services.AddScoped<IVocabPlanChangeRepository, VocabPlanChangeRepository>();
builder.Services.AddScoped<IVocabPlanDayRepository, VocabPlanDayRepository>();
builder.Services.AddScoped<IVocabIssuedQuestionRepository, VocabIssuedQuestionRepository>();
builder.Services.AddScoped<IVocabAttemptRepository, VocabAttemptRepository>();

builder.Services.AddScoped<StudentProfileDomainService>();
builder.Services.AddScoped<StudentUserMappingDomainService>();
builder.Services.AddScoped<StudentOpenSubjectDomainService>();
builder.Services.AddScoped<ImageUploadDomainService>();
builder.Services.AddScoped<ProcessingUploadScanService>();
builder.Services.AddScoped<VocabularyMemoryService>();
builder.Services.AddScoped<VocabularyPlanService>();
builder.Services.AddScoped<VocabularyLearningService>();
builder.Services.AddScoped<VocabularyAudioService>();
builder.Services.AddScoped<IVocabularyAudioSource, LexarborAudioSource>();
builder.Services.AddScoped<IVocabularyOverviewRepository, VocabularyOverviewRepository>();
builder.Services.AddScoped<VocabularyOverviewService>();
builder.Services.AddScoped<IVocabularyPlanStatsRepository, VocabularyPlanStatsRepository>();
builder.Services.AddScoped<VocabularyPlanStatsService>();
builder.Services.AddScoped<IVocabularyCheckInRepository, VocabularyCheckInRepository>();
builder.Services.AddScoped<VocabularyCheckInService>();
builder.Services.AddScoped<IVocabularyErrorProneRepository, VocabularyErrorProneRepository>();
builder.Services.AddScoped<VocabularyErrorProneService>();
builder.Services.AddScoped<IVocabularyWordListRepository, VocabularyWordListRepository>();
builder.Services.AddScoped<VocabularyWordListService>();
builder.Services.AddOptions<VocabularyErrorProneOptions>()
    .Bind(builder.Configuration.GetSection(VocabularyErrorProneOptions.SectionName));
builder.Services.AddSingleton<Microsoft.Extensions.Options.IValidateOptions<VocabularyErrorProneOptions>, VocabularyErrorProneOptionsValidation>();
builder.Services.AddSingleton(TimeProvider.System);

// Lexarbor 词库客户端（IKKT4U）：内网匿名调用（ADR-0019，不带任何凭据），超时 5 秒；
// 基地址来自 Consul/环境变量/appsettings 的 Lexarbor:BaseUrl（空默认值 = 未配置）。
builder.Services.Configure<LexarborOptions>(builder.Configuration.GetSection(LexarborOptions.SectionName));
builder.Services.AddHttpClient<ILexarborClient, LexarborClient>()
    .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5));
builder.Services.AddScoped<IVocabularyPlanScopeReader, LexarborCatalogReader>();
builder.Services.AddScoped<IVocabularyScopeEntryReader, LexarborScopeEntryReader>();
builder.Services.AddScoped<IVocabularyQuestionGenerator, LexarborQuestionGenerator>();
// 学生生词本（ADR-0027）：Lexarbor 集成接口用本地服务身份签名（Lexarbor:Integration:*）。
// 未启用时生词本搜索与投稿返回 503；已有条目、背单词与其余能力不受影响。
builder.Services.AddSingleton(provider => LexarborIntegrationOptions.Read(provider.GetRequiredService<IConfiguration>()));
builder.Services.AddTransient<LexarborServiceTokenHandler>();
builder.Services.AddHttpClient(LexarborIntegrationClient.HttpClientName)
    .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(5))
    .AddHttpMessageHandler<LexarborServiceTokenHandler>();
builder.Services.AddScoped<LexarborIntegrationClient>();
builder.Services.AddScoped<IVocabularyNotebookCatalog>(provider => provider.GetRequiredService<LexarborIntegrationClient>());
builder.Services.AddScoped<IVocabNotebookRepository, VocabNotebookRepository>();
builder.Services.AddScoped<VocabularyNotebookService>();
builder.Services.AddScoped<IVocabularyNotebookSource>(provider => provider.GetRequiredService<VocabularyNotebookService>());
// Photo import (ADR-0027): StructaDoc image recognition (scoped image:recognize key) and an OpenAI-compatible model
// check, both off unless VocabularyPhotoImport:Enabled; enabled with incomplete settings fails startup by key name.
// The photo passes through and is stored nowhere.
var photoImportAi = builder.Configuration.GetSection(VocabularyPhotoImportAiOptions.SectionName).Get<VocabularyPhotoImportAiOptions>()
    ?? new VocabularyPhotoImportAiOptions();
var photoImport = VocabularyPhotoImportOptions.Read(builder.Configuration, photoImportAi);
builder.Services.AddSingleton(photoImport);
builder.Services.AddSingleton(photoImportAi);
// The budget is enforced per exchange; the client itself never times out first.
builder.Services.AddHttpClient(StructaDocPhotoRecognizer.HttpClientName)
    .ConfigureHttpClient(client => client.Timeout = Timeout.InfiniteTimeSpan);
builder.Services.AddHttpClient("VocabularyPhotoImportAi");
builder.Services.AddSingleton<IVocabularyPhotoRecognizer, StructaDocPhotoRecognizer>();
builder.Services.AddSingleton<IVocabularyPhotoChecker>(sp => new VocabularyPhotoAiChecker(
    photoImport.Enabled
        ? new Ruoyu.Study.Common.Ai.OpenAiCompatibleClient(sp.GetRequiredService<IHttpClientFactory>().CreateClient("VocabularyPhotoImportAi"), photoImportAi,
            sp.GetRequiredService<ILogger<Ruoyu.Study.Common.Ai.OpenAiCompatibleClient>>())
        : null,
    photoImportAi,
    sp.GetRequiredService<ILogger<VocabularyPhotoAiChecker>>()));
builder.Services.AddScoped<VocabularyPhotoImportService>();

// Doctheca 教材录音只读适配（ADR-0021）：内网匿名调用，不带凭据、Cookie 或重定向；
// 基地址来自 Consul/环境变量/appsettings 的 Doctheca:BaseUrl（空默认值 = 未配置，路由返回 503）。
// JSON 读取 5 秒（含响应体）；字节转发只限制等待响应头 40 秒（Doctheca 自身存储读取上限 30 秒），
// 且移除 HttpClient 日志，避免记录带 token 的请求地址。
builder.Services.AddTextbookAudio(builder.Configuration);
builder.Services.AddScoped<ITextbookListeningRepository, TextbookListeningRepository>();
builder.Services.AddScoped<TextbookListeningService>();
builder.Services.AddScoped<IListeningCalendarRepository, ListeningCalendarRepository>();
builder.Services.AddScoped<ILoginQuoteRepository, LoginQuoteRepository>();
// Sign-in page lines: optional AI provider for candidates (LoginQuoteAi); without it the pool is managed by hand.
var loginQuoteAi = builder.Configuration.GetSection(LoginQuoteAiOptions.SectionName).Get<LoginQuoteAiOptions>() ?? new LoginQuoteAiOptions();
builder.Services.AddSingleton(loginQuoteAi);
builder.Services.AddHttpClient("LoginQuoteAi");
if (loginQuoteAi.IsConfigured && !loginQuoteAi.IsUsable)
    Console.WriteLine("LoginQuoteAi has a key but no usable BaseUrl or Model; AI candidates are off.");
builder.Services.AddSingleton(sp => new LoginQuoteGenerator(
    loginQuoteAi.IsUsable
        ? new Ruoyu.Study.Common.Ai.OpenAiCompatibleClient(sp.GetRequiredService<IHttpClientFactory>().CreateClient("LoginQuoteAi"), loginQuoteAi,
            sp.GetRequiredService<ILogger<Ruoyu.Study.Common.Ai.OpenAiCompatibleClient>>())
        : null,
    loginQuoteAi,
    LoginQuoteAudience.Students,
    sp.GetRequiredService<ILogger<LoginQuoteGenerator>>()));
builder.Services.AddScoped<ListeningCalendarService>();

// VocabularyLearning:Fsrs — 非法配置（retention、阶段阈值、步骤）使启动失败，
// 错误只引用对应的配置键。
builder.Services.AddOptions<VocabularyFsrsOptions>()
    .Bind(builder.Configuration.GetSection(VocabularyFsrsOptions.SectionName));
builder.Services.AddSingleton<Microsoft.Extensions.Options.IValidateOptions<VocabularyFsrsOptions>, VocabularyFsrsOptionsValidation>();

// VocabularyLearning:SlowAnswerMs / QuestionExpiryMinutes（IKKT4V）— 同模式的启动校验。
builder.Services.AddOptions<VocabularyLearningOptions>()
    .Bind(builder.Configuration.GetSection(VocabularyLearningOptions.SectionName));
builder.Services.AddSingleton<Microsoft.Extensions.Options.IValidateOptions<VocabularyLearningOptions>, VocabularyLearningOptionsValidation>();

builder.Services.AddSingleton<IUploadAnalysisQueue, UploadAnalysisQueue>();
builder.Services.AddScoped<IImageClassifier, SimpleImageClassifier>();

builder.Services.AddHostedService<ImageClassificationWorker>();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<StudentDbContext>("studentdb");

builder.Services.Configure<FingerprintCleanupOptions>(
    builder.Configuration.GetSection("FingerprintCleanup"));
builder.Services.AddHostedService<FingerprintCleanupWorker>();


var app = builder.Build();

app.Logger.LogInformation("Student Learning Service starting");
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
app.Logger.LogInformation("OSS: {OssType}", useLocalOss ? "local" : $"{ossOptions.InternalEndpoint}/{ossOptions.BucketName}");

app.Logger.LogInformation("ImageClassificationWorker: Enabled=true");
app.Logger.LogInformation("FingerprintCleanupWorker: Enabled=true");

// Fail fast on invalid VocabularyLearning:Fsrs and learning orchestration
// configuration, before the database initialization and endpoint mapping below.
_ = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<VocabularyFsrsOptions>>().Value;
_ = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<VocabularyErrorProneOptions>>().Value;
_ = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<VocabularyLearningOptions>>().Value;
_ = app.Services.GetRequiredService<LexarborIntegrationOptions>();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
    var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
    await DatabaseInitializer.InitializeAsync(dbContext, loggerFactory);
}

app.UseTextbookAudioNoStore();
app.UseAuthentication();
app.UseAuthorization();

app.MapStudentHttpEndpoints();
app.MapImageUploadHttpEndpoints();
app.MapOssHttpEndpoints();
app.MapSourceSnapshotHttpEndpoints();
app.MapSourceHandoffHttpEndpoints();
app.MapTextbookAudioHttpEndpoints();
app.MapListeningCalendar();
app.MapLoginQuoteHttpEndpoints();
app.MapVocabularyPlanHttpEndpoints();
app.MapVocabularyNotebookHttpEndpoints();
app.MapVocabularyLearningHttpEndpoints();
app.MapVocabularyOverviewHttpEndpoints();
app.MapVocabularyPlanStatsHttpEndpoints();
app.MapVocabularyCheckInHttpEndpoints();
app.MapVocabularyErrorProneHttpEndpoints();
app.MapVocabularyWordListHttpEndpoints();
app.MapHealthChecks("/health");

app.MapGet("/", () => "Student Learning WebAPI Service is running.");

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
