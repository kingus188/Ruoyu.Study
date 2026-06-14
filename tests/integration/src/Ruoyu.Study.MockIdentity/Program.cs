using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

var port = builder.Configuration.GetValue<int?>("Port") ?? 5020;
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(port);
});

var app = builder.Build();

// 固定 RSA 密钥（与 TestJwtHelper 使用相同的密钥生成逻辑）
var rsa = RSA.Create(2048);
var rsaSecurityKey = new RsaSecurityKey(rsa);
var signingCredentials = new SigningCredentials(rsaSecurityKey, SecurityAlgorithms.RsaSha256);
const string issuer = "Ruoyu.Study.Testing";
const string audience = "Ruoyu.Study";

// JWKS 端点
app.MapGet("/.well-known/jwks.json", () =>
{
    var parameters = rsa.ExportParameters(false);
    var modulus = Convert.ToBase64String(parameters.Modulus!);
    var exponent = Convert.ToBase64String(parameters.Exponent!);

    return Results.Ok(new
    {
        keys = new[]
        {
            new
            {
                kty = "RSA",
                use = "sig",
                kid = "test-key-1",
                alg = "RS256",
                n = modulus,
                e = exponent
            }
        }
    });
});

// 用户名密码登录（管理员）
app.MapPost("/api/auth/login", (LoginRequest request) =>
{
    if (request.Username == "admin" && request.Password == "admin123")
    {
        var token = GenerateToken(new[]
        {
            new Claim("sub", "admin"),
            new Claim("role", "admin"),
            new Claim("name", "Admin User"),
        });
        return Results.Ok(new { token });
    }

    return Results.Unauthorized();
});

// SMS 登录（学生/教师）
app.MapPost("/api/auth/sms-login", (SmsLoginRequest request) =>
{
    // 固定验证码 123456
    if (request.Code != "123456")
        return Results.Unauthorized();

    var role = request.Role?.ToLowerInvariant() switch
    {
        "teacher" => "teacher",
        _ => "student"
    };

    var token = GenerateToken(new[]
    {
        new Claim("sub", request.Phone ?? "test-user"),
        new Claim("role", role),
        new Claim("phone", request.Phone ?? ""),
    });
    return Results.Ok(new { token });
});

app.MapGet("/", () => "Mock Identity Service is running");

app.Run();

string GenerateToken(IEnumerable<Claim> claims)
{
    var now = DateTime.UtcNow;
    var tokenClaims = new List<Claim>
    {
        new(JwtRegisteredClaimNames.Iss, issuer),
        new(JwtRegisteredClaimNames.Aud, audience),
        new(JwtRegisteredClaimNames.Iat, new DateTimeOffset(now).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
        new(JwtRegisteredClaimNames.Nbf, new DateTimeOffset(now).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
        new(JwtRegisteredClaimNames.Exp, new DateTimeOffset(now.AddHours(1)).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
    };
    tokenClaims.AddRange(claims);

    var tokenDescriptor = new SecurityTokenDescriptor
    {
        Issuer = issuer,
        Audience = audience,
        SigningCredentials = signingCredentials,
        Subject = new ClaimsIdentity(tokenClaims),
        Expires = now.AddHours(1),
    };

    var handler = new JwtSecurityTokenHandler();
    return handler.CreateEncodedJwt(tokenDescriptor);
}

record LoginRequest(string Username, string Password);
record SmsLoginRequest(string? Phone, string Code, string? Role);
