using System;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;
using Ruoyu.Study.Auth.Service;

var builder = WebApplication.CreateBuilder(args);

// ========== 1. 启动时在内存中生成 RSA 密钥对 ==========
var rsa = RSA.Create(2048);
var rsaKey = new RsaSecurityKey(rsa)
{
    KeyId = Guid.NewGuid().ToString()
};

// 注册为单例，供发证时使用
builder.Services.AddSingleton(rsaKey);

// 注册 JWT 配置
var jwtOptions = new JwtOptions
{
    Issuer = builder.Configuration["Jwt:Issuer"] ?? "ruoyu.study.auth",
    Audience = builder.Configuration["Jwt:Audience"] ?? "ruoyu.study.microservices",
    TokenExpirationHours = int.Parse(builder.Configuration["Jwt:TokenExpirationHours"] ?? "2")
};
builder.Services.AddSingleton(jwtOptions);

// ========== 2. 配置 gRPC 服务 ==========
builder.Services.AddGrpc();

// ========== 3. 注册 Auth 服务实现 ==========
builder.Services.AddScoped<AuthServiceImpl>();

var app = builder.Build();

// ========== 4. 暴露 JWKS 公钥发现接口 ==========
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
app.MapGet("/", () => "Ruoyu.Study.Auth Service - Identity Provider");

app.Run();
