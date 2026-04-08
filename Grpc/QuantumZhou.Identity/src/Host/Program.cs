using System;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Ruoyu.Study.Auth.Database;
using Ruoyu.Study.Auth.Domain;
using Ruoyu.Study.Auth.Service;
using Ruoyu.Study.Auth.Validators;

var builder = WebApplication.CreateBuilder(args);

// ========== 1. 配置数据库 ==========
builder.Services.AddDbContext<IdentityDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

// ========== 2. 启动时在内存中生成 RSA 密钥对 ==========
var rsa = RSA.Create(2048);
var rsaKey = new RsaSecurityKey(rsa)
{
    KeyId = Guid.NewGuid().ToString()
};
builder.Services.AddSingleton(rsaKey);

// ========== 3. 配置 JWT 选项 ==========
var jwtOptions = new JwtOptions
{
    Issuer = builder.Configuration["Jwt:Issuer"] ?? "QuantumZhou.Identity",
    Audience = builder.Configuration["Jwt:Audience"] ?? "QuantumZhou.microservices",
    TokenExpirationHours = int.Parse(builder.Configuration["Jwt:TokenExpirationHours"] ?? "2")
};
builder.Services.AddSingleton(jwtOptions);

// ========== 4. 配置刷新令牌选项 ==========
var refreshTokenOptions = new RefreshTokenOptions
{
    RefreshTokenExpirationDays = int.Parse(builder.Configuration["RefreshToken:ExpirationDays"] ?? "7")
};
builder.Services.AddSingleton(refreshTokenOptions);

// ========== 5. 注册 Claims 解析器 ==========
builder.Services.AddScoped<ClaimsResolver>();

// ========== 6. 注册验证器 (策略模式) ==========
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
    return new ValidatorFactory(validators);
});

// ========== 7. 配置 gRPC 服务 ==========
builder.Services.AddGrpc();

// ========== 8. 注册 Auth 服务实现 ==========
builder.Services.AddScoped<AuthServiceImpl>();

var app = builder.Build();

// ========== 9. 暴露 JWKS 公钥发现接口 ==========
app.MapGet("/.well-known/jwks", (RsaSecurityKey key) =>
{
    var jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(key);
    jwk.Use = "sig";
    return Results.Ok(new { keys = new[] { jwk } });
});

// 健康检查端点
app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTimeOffset.UtcNow }));

// gRPC 端点
app.MapGrpcService<AuthServiceImpl>();

// HTTP 根端点
app.MapGet("/", () => "QuantumZhou.Identity Service - Identity Provider");

app.Run();
