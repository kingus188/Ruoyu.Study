using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.IdentityModel.Tokens;
using Ruoyu.Study.Mistake.Contract.Protos;
using Ruoyu.Study.PortalAuthBff.Shared.Http;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Ruoyu.Study.Student.Contract.Protos;

AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

var builder = WebApplication.CreateBuilder(args);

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
    var authority = config["IdentityService:Authority"] ?? "http://localhost:5002";
    client.BaseAddress = new Uri(authority);
    client.Timeout = TimeSpan.FromSeconds(10);
    var logger = sp.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("Configuring Identity HTTP client: {Authority}", authority);
}).SetHandlerLifetime(TimeSpan.FromMinutes(5));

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

builder.Services.AddHttpClient("TeacherPortal", (sp, client) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    client.BaseAddress = new Uri(config["TeacherPortal:InternalUrl"] ?? "http://localhost:5004");
    client.Timeout = TimeSpan.FromSeconds(3);
});

// ========== Homework BFF 透传（5009） ==========
// JwtForwardingHandler 从当前 HttpContext 读取 Authorization 头透传给 homework 服务。
// BFF controller 仅透传 method/path/query/body，不注入或改写 studentId/teacherId。
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient("HomeworkService", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Services:Homework:Url"] ?? "http://localhost:5009");
    client.DefaultRequestHeaders.Add("Accept", "application/json");
})
.AddHttpMessageHandler<JwtForwardingHandler>();
builder.Services.AddScoped<HomeworkProxyService>();

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 20 * 1024 * 1024;
});

// In-process cache for upload-part SHA-256 passthrough (Plan C): key=stagingPath,
// TTL=1h. Shared by ImageController and UploadRecordController so append-images can
// read hashes written by upload-part. Registered as Singleton by AddMemoryCache.
builder.Services.AddMemoryCache();

builder.WebHost.ConfigureKestrel(options =>
{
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
    opts.Authority = builder.Configuration["IdentityService:Authority"] ?? "http://localhost:5002";
    opts.AppId = builder.Configuration["IdentityService:AppId"] ?? string.Empty;
    opts.AppSecret = builder.Configuration["IdentityService:AppSecret"] ?? string.Empty;
});
builder.Services.AddSingleton<IIdentitySmsService, IdentitySmsService>();
builder.Services.AddSingleton<IIdentityTokenExchange, IdentityTokenExchange>();

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "User Portal API", Version = "v1" });
});

var app = builder.Build();

app.Logger.LogInformation("User Portal starting");
app.Logger.LogInformation("Listening: {Urls}", Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? "(default: 5000)");
app.Logger.LogInformation("Downstream: Teacher Portal={TeacherPortal}",
    builder.Configuration["TeacherPortal:InternalUrl"] ?? "(not configured)");

app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "User Portal API v1"));
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/", () => "User WebApi is running.").AllowAnonymous();
app.MapGet("/health", () => Results.Ok("healthy")).AllowAnonymous();

app.Run();

public partial class Program { }
