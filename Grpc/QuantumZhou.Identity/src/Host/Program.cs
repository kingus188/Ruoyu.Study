using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Repositories;
using QuantumZhou.Identity.Domain;
using QuantumZhou.Identity.Domain.Validators;
using QuantumZhou.Identity.Domain.Services;
using QuantumZhou.Identity.Domain.Services.Sms;
using QuantumZhou.Identity.Domain.Services.WeChat;
using QuantumZhou.Identity.Service;

var builder = WebApplication.CreateBuilder(args);

// ========== 1. Database ==========
builder.Services.AddDbContext<IdentityDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

// ========== 2. HttpClient for Callback ==========
builder.Services.AddHttpClient("Callback");

// ========== 3. RSA Key Manager ==========
builder.Services.AddSingleton<IKeyManager, KeyManager>();

// ========== 4. JWT Options ==========
var jwtOptions = new JwtOptions
{
    Issuer = builder.Configuration["Jwt:Issuer"] ?? "QuantumZhou.Identity",
    Audience = builder.Configuration["Jwt:Audience"] ?? "QuantumZhou.microservices",
    TokenExpirationHours = int.Parse(builder.Configuration["Jwt:TokenExpirationHours"] ?? "2")
};
jwtOptions.Validate();
builder.Services.AddSingleton(jwtOptions);

// ========== 5. Password Hasher ==========
builder.Services.AddSingleton(new PasswordHasherOptions
{
    WorkFactor = int.Parse(builder.Configuration["PasswordHasher:WorkFactor"] ?? "11")
});
builder.Services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();

// ========== 6. Refresh Token Options ==========
var refreshTokenOptions = new RefreshTokenOptions
{
    RefreshTokenExpirationDays = int.Parse(builder.Configuration["RefreshToken:ExpirationDays"] ?? "7")
};
refreshTokenOptions.Validate();
builder.Services.AddSingleton(refreshTokenOptions);

// ========== 7. Claims Resolver ==========
builder.Services.AddScoped<ClaimsResolver>();

// ========== 8. Callback Service ==========
builder.Services.AddScoped<ICallbackService, CallbackService>();

// ========== 9. SMS OTP Services ==========
var smsOptions = new SmsOptions
{
    OtpTtlSeconds = int.Parse(builder.Configuration["Sms:OtpTtlSeconds"] ?? "300"),
    MaxAttempts = int.Parse(builder.Configuration["Sms:MaxAttempts"] ?? "5"),
    LockoutSeconds = int.Parse(builder.Configuration["Sms:LockoutSeconds"] ?? "600")
};
builder.Services.AddSingleton(smsOptions);
builder.Services.AddSingleton<IOtpService, InMemoryOtpService>();
builder.Services.AddSingleton<ISmsSender, LoggingSmsSender>();

// ========== 10. WeChat API Client ==========
var wechatOptions = new WechatOptions
{
    AppId = builder.Configuration["WeChat:AppId"] ?? string.Empty,
    AppSecret = builder.Configuration["WeChat:AppSecret"] ?? string.Empty,
    ApiBaseUrl = builder.Configuration["WeChat:ApiBaseUrl"] ?? "https://api.weixin.qq.com"
};
builder.Services.AddSingleton(wechatOptions);
builder.Services.AddHttpClient<IWechatApiClient, WechatApiClient>(client =>
{
    client.BaseAddress = new Uri(wechatOptions.ApiBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(10);
});

// ========== 11. Repository Layer ==========
builder.Services.AddScoped<IAccountRepository, AccountRepository>();
builder.Services.AddScoped<IPasswordCredentialRepository, PasswordCredentialRepository>();
builder.Services.AddScoped<IUserLoginRepository, UserLoginRepository>();
builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
builder.Services.AddScoped<IAppRegistrationRepository, AppRegistrationRepository>();
builder.Services.AddScoped<ISecurityKeyRepository, SecurityKeyRepository>();
builder.Services.AddScoped<IUnitOfWork, EfCoreUnitOfWork>();

// ========== 12. Validators (Auto-registered) ==========
builder.Services.AddScoped<IIdentityValidator, PasswordValidator>();
builder.Services.AddScoped<IIdentityValidator, SmsValidator>();
builder.Services.AddScoped<IIdentityValidator, WechatValidator>();
builder.Services.AddScoped<IIdentityValidator, RefreshTokenValidator>();

// ========== 13. Validator Factory (auto-builds dictionary from injected validators) ==========
builder.Services.AddScoped<ValidatorFactory>();

// ========== 14. Background Cleanup Service ==========
builder.Services.AddHostedService<CleanupWorker>();

// ========== 15. gRPC ==========
builder.Services.AddGrpc();

// ========== 16. Health Checks ==========
builder.Services.AddHealthChecks()
    .AddDbContextCheck<IdentityDbContext>("database");

// ========== 17. Auth Service ==========
builder.Services.AddScoped<AuthServiceImpl>();

var app = builder.Build();

// ========== 18. Health Check Endpoint ==========
app.MapHealthChecks("/health");

// ========== 19. JWKS Discovery ==========
app.MapGet("/.well-known/jwks", (IKeyManager keyManager) =>
{
    var key = keyManager.GetCurrentKey();
    var rsa = key.Rsa ?? throw new InvalidOperationException("Key is not RSA");
    var parameters = rsa.ExportParameters(false);

    var jwk = new
    {
        kty = "RSA",
        use = "sig",
        kid = key.KeyId,
        alg = "RS256",
        n = Base64UrlEncoder.Encode(parameters.Modulus!),
        e = Base64UrlEncoder.Encode(parameters.Exponent!)
    };

    return Results.Ok(new { keys = new[] { jwk } });
});

app.MapGrpcService<AuthServiceImpl>();

app.MapGet("/", () => "QuantumZhou.Identity Service - Identity Provider");

// ========== 20. Database Initialization ==========
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
    db.Database.EnsureCreated();
}

app.Run();
