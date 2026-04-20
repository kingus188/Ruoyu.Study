using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Domain;
using QuantumZhou.Identity.Domain.Validators;
using QuantumZhou.Identity.Service;

var builder = WebApplication.CreateBuilder(args);

// ========== 1. 配置数据库 ==========
builder.Services.AddDbContext<IdentityDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

// ========== 2. 配置 HttpClient (用于回调服务) ==========
builder.Services.AddHttpClient("Callback");

// ========== 3. 注册密钥管理器 (缺陷2修复 - 持久化RSA密钥) ==========
builder.Services.AddSingleton<IKeyManager, KeyManager>();

// ========== 4. 配置 JWT 选项 ==========
var jwtOptions = new JwtOptions
{
    Issuer = builder.Configuration["Jwt:Issuer"] ?? "QuantumZhou.Identity",
    Audience = builder.Configuration["Jwt:Audience"] ?? "QuantumZhou.microservices",
    TokenExpirationHours = int.Parse(builder.Configuration["Jwt:TokenExpirationHours"] ?? "2")
};
jwtOptions.Validate();
builder.Services.AddSingleton(jwtOptions);

// ========== 5. 配置刷新令牌选项 ==========
var refreshTokenOptions = new RefreshTokenOptions
{
    RefreshTokenExpirationDays = int.Parse(builder.Configuration["RefreshToken:ExpirationDays"] ?? "7")
};
refreshTokenOptions.Validate();
builder.Services.AddSingleton(refreshTokenOptions);

// ========== 6. 注册 Claims 解析器 ==========
builder.Services.AddScoped<ClaimsResolver>();

// ========== 7. 注册回调服务 (缺陷1修复 - 动态注入) ==========
builder.Services.AddScoped<ICallbackService, CallbackService>();

// ========== 8. 注册验证器 (策略模式) ==========
builder.Services.AddScoped<PasswordValidator>();
builder.Services.AddScoped<SmsValidator>();
builder.Services.AddScoped<WechatValidator>();
builder.Services.AddScoped<RefreshTokenValidator>();
builder.Services.AddScoped<ValidatorFactory>(sp =>
{
    var validators = new IIdentityValidator[]
    {
        sp.GetRequiredService<PasswordValidator>(),
        sp.GetRequiredService<SmsValidator>(),
        sp.GetRequiredService<WechatValidator>(),
        sp.GetRequiredService<RefreshTokenValidator>()
    };
    return new ValidatorFactory(validators, sp.GetRequiredService<ILogger<ValidatorFactory>>());
});

// ========== 9. 注册后台清理服务 (缺陷4修复) ==========
builder.Services.AddHostedService<CleanupWorker>();

// ========== 10. 配置 gRPC 服务 ==========
builder.Services.AddGrpc();

// ========== 11. 配置健康检查 ==========
builder.Services.AddHealthChecks()
    .AddDbContextCheck<IdentityDbContext>("database");

// ========== 12. 注册 Auth 服务实现 ==========
builder.Services.AddScoped<AuthServiceImpl>();

var app = builder.Build();

// ========== 13. 暴露健康检查接口 ==========
app.MapHealthChecks("/health");

// ========== 14. 暴露 JWKS 公钥发现接口 ==========
app.MapGet("/.well-known/jwks", (IKeyManager keyManager) =>
{
    var key = keyManager.GetCurrentKey();
    var jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(key);
    jwk.Use = "sig";
    return Results.Ok(new { keys = new[] { jwk } });
});

app.MapGrpcService<AuthServiceImpl>();

app.MapGet("/", () => "QuantumZhou.Identity Service - Identity Provider");

// ========== 15. 自动建表 (CodeFirst) ==========
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
    db.Database.EnsureCreated();
}

app.Run();
