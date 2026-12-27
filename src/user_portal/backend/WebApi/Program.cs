using Ruoyu.Study.PortalAuthBff.Shared.OpenAgent;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions;
using Ruoyu.Study.PortalAuthBff.Shared.Emenda;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared;
using Ruoyu.Study.AdminConsole;
using Microsoft.AspNetCore.Http.Features;
using Ruoyu.Study.Common.Authentication;
using Ruoyu.Study.Consul.Shared;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using WebApi.Services;
using WebApi.Models;
using WebApi.Mcp;

var builder = WebApplication.CreateBuilder(args);

// ========== Consul Configuration Source ==========
builder.Configuration.AddRuoyuConsulConfiguration(builder.Configuration);
var consulOptions = RuoyuConsulOptions.Bind(builder.Configuration);
var consulRuntimeState = RuoyuConsulRuntimeState.Instance;

// ========== Serilog (Console + Grafana Loki) ==========
builder.Configuration.AddRuoyuLokiSink();
builder.Host.UseRuoyuSerilog("Ruoyu.Study.UserPortal");

var appId = builder.Configuration["IdentityService:AppId"];
var appSecret = builder.Configuration["IdentityService:AppSecret"];
if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(appSecret))
{
    throw new InvalidOperationException(
        "IdentityService:AppId and IdentityService:AppSecret must be configured. " +
        "Register an app in Identity service and set these values before starting.");
}

builder.Services.AddRuoyuJwtBearer(builder.Configuration, builder.Environment);
// Administration console (ADR-0030): SignaCore administrators sign in at /console/ with their own
// session; the end-user Bearer scheme above stays the default for every other route.
builder.Services.AddAdminConsole(builder.Configuration, UserPortalConsole.Portal);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173"];
        policy.WithOrigins(origins)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddHttpClient("IdentityService", (sp, client) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var authority = config["IdentityService:Authority"]!;
    client.BaseAddress = new Uri(authority);
    client.Timeout = TimeSpan.FromSeconds(10);
    var logger = sp.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("Configuring Identity HTTP client: {Authority}", authority);
}).SetHandlerLifetime(TimeSpan.FromMinutes(5));

builder.Services.AddStudentSharedOriginals();
builder.Services.AddStudentHttpClient(builder.Configuration["StudentService:Url"] ?? "http://localhost:5005");

// Administration console (ADR-0030): Student's administrative contract and SignaCore account lookups.
builder.Services.AddHttpClient<ConsoleStudentClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["StudentService:Url"] ?? "http://localhost:5005");
    // Each call sets its own budget (ConsoleStudentClient): 15 s, 60 s for AI generation, 2 s for the sign-in page.
    client.Timeout = Timeout.InfiniteTimeSpan;
});
builder.Services.AddHttpClient<ConsoleMistakeClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["MistakeService:Url"] ?? "http://localhost:5007");
    client.Timeout = TimeSpan.FromSeconds(30);
}).AddMistakeApiKey(builder.Configuration["MistakeService:ApiKey"]);

builder.Services.AddMistakeHttpClient(
    builder.Configuration["MistakeService:Url"] ?? "http://localhost:5007",
    builder.Configuration["MistakeService:ApiKey"]);
builder.Services.AddEmendaHttpClient(builder.Configuration);
builder.Services.AddRuoyuMcp();
builder.Services.AddHttpClient<WorksheetPrintImageClient>(client => client.Timeout = TimeSpan.FromSeconds(180))
    .RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });

builder.Services.AddHttpClient("TeacherPortal", (sp, client) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    client.BaseAddress = new Uri(config["TeacherPortal:Url"] ?? "http://localhost:5004");
    client.Timeout = TimeSpan.FromSeconds(3);
});

// Homework BFF forwarding to port 5009.
// The BFF is the authorization boundary and does not forward user JWTs to Homework.
builder.Services.AddHttpContextAccessor();
Ruoyu.Study.MistakeBff.HttpClients.PracticeProxy.Register(builder.Services);
builder.Services.AddHttpClient("HomeworkService", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["HomeworkService:Url"] ?? "http://localhost:5009");
    client.DefaultRequestHeaders.Add("Accept", "application/json");
});
builder.Services.AddScoped<WebApi.Services.HomeworkProxyService>();
// Verify that client-selected studentId values belong to the authenticated account.
builder.Services.AddScoped<StudentAuthorizationService>();
builder.Services.AddSingleton<VocabularyPhotoImportJobs>();

builder.Services.AddHttpClient("StudentVocabulary", (sp, client) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    client.BaseAddress = new Uri((config["StudentService:Url"] ?? "http://localhost:5005").TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(5);
});
// Photo import previews wait for StructaDoc recognition and Lexarbor lookup (ADR-0027).
builder.Services.AddHttpClient(StudentVocabularyProxyService.PhotoClientName, (sp, client) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    client.BaseAddress = new Uri((config["StudentService:Url"] ?? "http://localhost:5005").TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(300);
});
builder.Services.AddScoped<StudentVocabularyProxyService>();
builder.Services.AddScoped<StudentTextbookAudioProxyService>();
builder.Services.AddSingleton(new AiTutorOptions(builder.Configuration["AiTutorService:Url"], builder.Configuration.GetSection("AiTutorService")));
builder.Services.AddScoped<AiTutorClient>();
builder.Services.AddScoped<AiTutorChatClient>();
builder.Services.AddSingleton<TutoringRoute>();
builder.Services.AddScoped<TutoringGeneration>();
builder.Services.AddSingleton<TutoringTitles>();
builder.Services.AddHostedService(services => services.GetRequiredService<TutoringTitles>());
builder.Services.AddHttpClient(TutoringRoute.Client, c => c.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(AiTutorClient.CreateHandler).RemoveAllLoggers();
builder.Services.AddScoped<AiTutorStateClient>();
builder.Services.AddScoped<AiTutorMemoryClient>();
builder.Services.AddSingleton<AiTutorLearningLeases>();
builder.Services.AddScoped<AiTutorMistakeReader>();
builder.Services.AddScoped<AiTutorQuestionPreparer>();
builder.Services.AddScoped<AiTutorQuestionHistoryClient>();
builder.Services.AddHttpClient(AiTutorMistakeReader.ImageClient, client => client.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false })
    .RemoveAllLoggers();
builder.Services.AddHttpClient("AiTutor", client => client.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(AiTutorClient.CreateHandler)
    .RemoveAllLoggers();
builder.Services.AddHttpClient(StudentTextbookAudioProxyService.JsonClient, (sp, client) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    client.BaseAddress = new Uri((config["StudentService:Url"] ?? "http://localhost:5005").TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(5);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false });
// Textbook audio bytes: 45 s to response headers (Student allows Doctheca 40 s), then bounded only by the caller.
// Requests carry the playback token in the query, so this client has no request logging.
builder.Services.AddHttpClient(StudentTextbookAudioProxyService.ContentClient, (sp, client) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    client.BaseAddress = new Uri((config["StudentService:Url"] ?? "http://localhost:5005").TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(45);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false })
    .RemoveAllLoggers();

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 20 * 1024 * 1024;
});


// HTTP listen port is hardcoded to 5003 (not configurable via ASPNETCORE_URLS).
// host port mapping is controlled by start-api.sh: -p ${Port}:5003.
const int httpPort = 5003;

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
    opts.IncludeClassifications = true;
    opts.UseFullGradeDisplayNames = true;
});

// ========== PortalAuthBff.Shared P1 (Identity SMS + token exchange) ==========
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

// Shared MistakeUploadBff controllers are discovered from the project reference; in User
// Portal their per-request studentId must belong to the authenticated account.
builder.Services.AddPortalAgent();
builder.Services.AddPortalSessions(builder.Configuration);
builder.Services.AddControllers(options =>
{
    options.Filters.Add<StudentOwnershipFilter>();
}).AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new EmendaQuestionResponseConverter()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "User Portal API", Version = "v1" });
});

builder.Services.AddScoped<Ruoyu.Study.PortalAuthBff.Shared.Services.ListeningCalendarProxy>();
builder.Services.AddHttpClient(Ruoyu.Study.PortalAuthBff.Shared.Services.ListeningCalendarProxy.ClientName, client =>
{
    client.BaseAddress = new Uri((builder.Configuration["StudentService:Url"] ?? "http://localhost:5005").TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(5);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false });

builder.Services.AddHttpClient("AnalysisArchive", client =>
{
    client.BaseAddress = new Uri((builder.Configuration["StudentService:Url"] ?? "http://localhost:5005").TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(25);
    client.MaxResponseContentBufferSize = 9 * 1024 * 1024;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false });

var app = builder.Build();
await app.Services.GetRequiredService<McpGrants>().InitializeAsync(app.Lifetime.ApplicationStopping);
var identityTrust = app.Services
    .GetRequiredService<Microsoft.Extensions.Options.IOptions<IdentityAuthenticationOptions>>()
    .Value;

app.Logger.LogInformation("User Portal starting");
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
app.Logger.LogInformation("Downstream: Teacher Portal={TeacherPortal}",
    builder.Configuration["TeacherPortal:Url"] ?? "(not configured)");

// Cover routing, CORS and authorization failures as well as successful links.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/textbook-audio") || context.Request.Path.StartsWithSegments("/api/ai-tutor"))
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.CacheControl = context.Request.Path.StartsWithSegments("/api/ai-tutor/tutoring")
                ? "no-store, no-transform" : "no-store";
            if (context.Request.Path.StartsWithSegments("/api/textbook-audio"))
            {
                // Playback links carry a token: never sniff relayed bytes or leak the link as a referrer.
                context.Response.Headers.XContentTypeOptions = "nosniff";
                context.Response.Headers["Referrer-Policy"] = "no-referrer";
            }
            return Task.CompletedTask;
        });
    await next(context);
});
app.UseMcpDiagnostics();
app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "User Portal API v1"));
}

// Learning questions, answers and signed playback must remain uncacheable, including authorization failures.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/vocabulary", out var remaining))
    {
        var segments = remaining.Value?.Trim('/').Split('/');
        if (segments is { Length: 3 } && segments[0].Equals("questions", StringComparison.OrdinalIgnoreCase)
                && (segments[2].Equals("audio", StringComparison.OrdinalIgnoreCase) || segments[2].Equals("answer", StringComparison.OrdinalIgnoreCase))
            || segments is { Length: 4 } && segments[0].Equals("students", StringComparison.OrdinalIgnoreCase)
                && (segments[2].Equals("questions", StringComparison.OrdinalIgnoreCase) || segments[2].Equals("reviews", StringComparison.OrdinalIgnoreCase))
                && segments[3].Equals("next", StringComparison.OrdinalIgnoreCase))
            context.Response.OnStarting(() =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return Task.CompletedTask;
            });
    }
    await next(context);
});

app.UseEmendaNoStore();
app.UsePasswordChangeNoStore();
app.UseLoginOptionsNoStore();
app.UseAdminConsole();
app.UsePortalSessions();
app.UseMiddleware<McpAccessMiddleware>();
app.UseMiddleware<SkillProtocol>();
app.UseAgentContext();
app.UseAuthentication();
app.UseAuthorization();

// MCP consent uses account links independently of the grant for interactive student access.
app.Use(async (context, next) =>
{
    var action = context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>();
    if (action != null && context.User.Identity?.IsAuthenticated == true
        && context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAllowAnonymous>() == null
        && !context.Request.Path.StartsWithSegments("/api/console")
        && !(action.ControllerTypeInfo.AsType() == typeof(WebApi.Controllers.AuthController)
             && action.ActionName is "Me" or "CheckTeacher"))
    {
        if (string.IsNullOrWhiteSpace(context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                                      ?? context.User.FindFirst("sub")?.Value))
        {
            context.Response.StatusCode = 403;
            await context.Response.WriteAsJsonAsync(new { success = false, errorCode = "STUDENT_FORBIDDEN" });
            return;
        }
        var membership = await WebApi.Services.TeacherMembership.ReadCallerAsync(context,
            context.RequestServices.GetRequiredService<IHttpClientFactory>());
        var mcpConsent = action.ControllerTypeInfo.AsType() == typeof(McpController);
        if (membership == null || (membership.IsTeacher && !membership.StudentPortalEnabled && !mcpConsent))
        {
            context.Response.StatusCode = membership != null ? 403 : 503;
            context.Response.Headers.CacheControl = "no-store";
            await context.Response.WriteAsJsonAsync(new { success = false,
                errorCode = membership != null ? "TEACHER_PORTAL_REQUIRED" : "STAFF_LOOKUP_UNAVAILABLE" });
            return;
        }
        context.Items[typeof(WebApi.Services.TeacherMembership)] = membership;
    }
    await next(context);
});

app.MapControllers();
app.MapMcp("/mcp").AllowAnonymous().WithMetadata(new McpAccessMiddleware.Required()).ExcludeFromDescription();
app.MapAdminConsoleAuth();

app.MapGet("/", () => "User WebApi is running.").AllowAnonymous();
app.MapGet("/health", () => Results.Ok("healthy")).AllowAnonymous();

app.Run();

public partial class Program { }
