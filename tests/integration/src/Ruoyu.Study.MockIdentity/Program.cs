using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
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

// RSA key for JWT signing (regenerated each start; tests re-login each run)
var rsa = RSA.Create(2048);
var rsaSecurityKey = new RsaSecurityKey(rsa) { KeyId = "test-key-1" };
var signingCredentials = new SigningCredentials(rsaSecurityKey, SecurityAlgorithms.RsaSha256);

// Issuer/Audience match real Identity service so UserPortal/TeacherPortal accept tokens
const string issuer = "QuantumZhou.Identity";
const string audience = "QuantumZhou.microservices";

// OIDC discovery endpoint (required by JwtBearer middleware for JWKS auto-discovery)
app.MapGet("/.well-known/openid-configuration", () =>
{
    var baseUrl = $"http://localhost:{port}";
    return Results.Ok(new
    {
        issuer,
        jwks_uri = $"{baseUrl}/.well-known/jwks.json",
        token_endpoint = $"{baseUrl}/api/auth/login",
        response_types_supported = new[] { "token" },
        subject_types_supported = new[] { "public" },
        id_token_signing_alg_values_supported = new[] { "RS256" }
    });
});

// JWKS endpoint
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

// Username/password login (admin)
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
        return Results.Ok(new { accessToken = token });
    }

    return Results.Unauthorized();
});

// SMS login (student/teacher) - fixed code 123456
app.MapPost("/api/auth/sms-login", (SmsLoginRequest request) =>
{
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
    return Results.Ok(new { accessToken = token });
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
