using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var port = builder.Configuration.GetValue<int?>("Port") ?? 5002;
var issuer = builder.Configuration["Identity:Issuer"] ?? $"http://localhost:{port}";
var legacyIssuer = builder.Configuration["Identity:LegacyIssuer"] ?? "QuantumZhou.Identity";
var audience = builder.Configuration["Identity:Audience"] ?? "QuantumZhou.microservices";
var baseUrl = (builder.Configuration["Identity:BaseUrl"] ?? $"http://localhost:{port}").TrimEnd('/');
var expectedAppId = builder.Configuration["Identity:AppId"];
var expectedAppSecret = builder.Configuration["Identity:AppSecret"];
var appRoles = builder.Configuration
    .GetSection("Identity:AppRoles")
    .Get<Dictionary<string, string>>() ?? new Dictionary<string, string>(StringComparer.Ordinal);

builder.WebHost.ConfigureKestrel(options => options.ListenAnyIP(port));
var app = builder.Build();

using var rsa = RSA.Create(2048);
using var wrongRsa = RSA.Create(2048);
var signingKey = new RsaSecurityKey(rsa) { KeyId = "signacore-test-key-1" };
var wrongSigningKey = new RsaSecurityKey(wrongRsa) { KeyId = "unknown-test-key" };

app.MapGet("/.well-known/openid-configuration", () => Results.Ok(new
{
    issuer,
    jwks_uri = $"{baseUrl}/.well-known/jwks.json",
    token_endpoint = $"{baseUrl}/oauth2/token",
    response_types_supported = new[] { "token" },
    grant_types_supported = new[] { "password", "refresh_token", "sms" },
    subject_types_supported = new[] { "public" },
    id_token_signing_alg_values_supported = new[] { SecurityAlgorithms.RsaSha256 }
}));

app.MapGet("/.well-known/jwks.json", () => Results.Ok(new
{
    keys = new[] { CreateJwk(rsa, signingKey.KeyId!) }
}));
app.MapGet("/.well-known/jwks", () => Results.Ok(new
{
    keys = new[] { CreateJwk(rsa, signingKey.KeyId!) }
}));

app.MapPost("/api/auth/sms-code", (HttpRequest request, SmsCodeRequest body) =>
{
    if (!HasValidAppCredentials(request))
    {
        return Results.Unauthorized();
    }

    return Results.Ok(new { success = !string.IsNullOrWhiteSpace(body.Phone), message = "123456" });
});

app.MapPost("/api/auth/token", ExchangeTokenAsync);
app.MapPost("/oauth2/token", ExchangeTokenAsync);

app.MapPost("/api/auth/revoke", (HttpRequest request) =>
    HasValidAppCredentials(request, credentialsOptional: true)
        ? Results.Ok(new { success = true })
        : Results.Unauthorized());

// Compatibility aliases retained for older integration cases.
app.MapPost("/api/auth/login", (HttpRequest request, LegacyLoginRequest body) =>
    ExchangeToken(new TokenRequest("password", body.Username, body.Password), request));
app.MapPost("/api/auth/sms-login", (HttpRequest request, LegacySmsLoginRequest body) =>
    ExchangeToken(new TokenRequest("sms", Phone: body.Phone, Code: body.Code, ClientType: body.Role), request));

app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));
app.MapGet("/health/ready", () => Results.Ok(new { status = "ready" }));
app.MapGet("/", () => "SignaCore-compatible identity contract fixture is running");

app.Run();

async Task<IResult> ExchangeTokenAsync(HttpRequest request)
{
    TokenRequest? tokenRequest;
    if (request.HasFormContentType)
    {
        var form = await request.ReadFormAsync();
        tokenRequest = new TokenRequest(
            form["grant_type"].FirstOrDefault() ?? form["grantType"].FirstOrDefault() ?? string.Empty,
            form["username"].FirstOrDefault(),
            form["password"].FirstOrDefault(),
            form["phone"].FirstOrDefault(),
            form["code"].FirstOrDefault(),
            form["refresh_token"].FirstOrDefault() ?? form["refreshToken"].FirstOrDefault(),
            form["client_type"].FirstOrDefault() ?? form["clientType"].FirstOrDefault(),
            form["token_profile"].FirstOrDefault() ?? form["tokenProfile"].FirstOrDefault());
    }
    else
    {
        tokenRequest = await request.ReadFromJsonAsync<TokenRequest>();
    }

    return tokenRequest is null
        ? Results.BadRequest(new { success = false, message = "invalid_request" })
        : ExchangeToken(tokenRequest, request);
}

IResult ExchangeToken(TokenRequest request, HttpRequest httpRequest)
{
    if (!HasValidAppCredentials(httpRequest, credentialsOptional: true))
    {
        return Results.Unauthorized();
    }

    var grantType = request.GrantType?.ToLowerInvariant();
    if (grantType == "password"
        && (request.Username != "admin" || request.Password is not ("admin123" or "test-password")))
    {
        return Results.Unauthorized();
    }

    if (grantType == "sms" && request.Code != "123456")
    {
        return Results.Unauthorized();
    }

    if (grantType == "refresh_token" && string.IsNullOrWhiteSpace(request.RefreshToken))
    {
        return Results.BadRequest(new { success = false, message = "invalid_refresh_token" });
    }

    if (grantType is not ("password" or "sms" or "refresh_token"))
    {
        return Results.BadRequest(new { success = false, message = "unsupported_grant_type" });
    }

    var role = ResolveRole(request, httpRequest);
    var userId = request.Phone ?? request.Username ?? "fixture-user";
    var profile = request.TokenProfile?.ToLowerInvariant();
    var tokenIssuer = profile switch
    {
        "legacy" => legacyIssuer,
        "wrong_issuer" => "https://untrusted-issuer.invalid",
        _ => issuer
    };
    var tokenAudience = profile == "wrong_audience" ? "wrong-audience" : audience;
    var now = DateTime.UtcNow;
    var notBefore = profile == "not_yet_valid" ? now.AddMinutes(5) : now.AddSeconds(-1);
    var expires = profile == "expired" ? now.AddMinutes(-2) : now.AddHours(1);
    var key = profile == "wrong_signature" ? wrongSigningKey : signingKey;
    var accessToken = GenerateToken(tokenIssuer, tokenAudience, userId, role, notBefore, expires, key);

    return Results.Ok(new
    {
        success = true,
        message = "ok",
        accessToken,
        refreshToken = $"mock-refresh-{role}",
        expiresIn = 3600,
        expiresAt = new DateTimeOffset(expires).ToUnixTimeSeconds(),
        userInfo = new
        {
            userId,
            username = request.Username ?? request.Phone ?? "fixture-user",
            authMethod = grantType,
            roles = new[] { role },
            permissions = Array.Empty<string>()
        }
    });
}

bool HasValidAppCredentials(HttpRequest request, bool credentialsOptional = false)
{
    if (string.IsNullOrWhiteSpace(expectedAppId) && string.IsNullOrWhiteSpace(expectedAppSecret))
    {
        return true;
    }

    if (credentialsOptional
        && !request.Headers.ContainsKey("X-Admin-AppId")
        && !request.Headers.ContainsKey("X-Admin-AppSecret"))
    {
        return true;
    }

    return string.Equals(request.Headers["X-Admin-AppId"], expectedAppId, StringComparison.Ordinal)
        && string.Equals(request.Headers["X-Admin-AppSecret"], expectedAppSecret, StringComparison.Ordinal);
}

string ResolveRole(TokenRequest request, HttpRequest httpRequest)
{
    if (string.Equals(request.GrantType, "password", StringComparison.OrdinalIgnoreCase))
    {
        return "admin";
    }

    if (string.Equals(request.GrantType, "refresh_token", StringComparison.OrdinalIgnoreCase)
        && request.RefreshToken?.StartsWith("mock-refresh-", StringComparison.Ordinal) == true)
    {
        return request.RefreshToken["mock-refresh-".Length..];
    }

    var requestAppId = httpRequest.Headers["X-Admin-AppId"].FirstOrDefault();
    if (!string.IsNullOrWhiteSpace(requestAppId)
        && appRoles.TryGetValue(requestAppId, out var configuredRole)
        && !string.IsNullOrWhiteSpace(configuredRole))
    {
        return configuredRole.Trim().ToLowerInvariant();
    }

    return request.ClientType?.ToLowerInvariant() switch
    {
        "teacher" => "teacher",
        "assistant" => "assistant",
        "admin" => "admin",
        _ => "student"
    };
}

static string GenerateToken(
    string tokenIssuer,
    string tokenAudience,
    string userId,
    string role,
    DateTime notBefore,
    DateTime expires,
    SecurityKey key)
{
    var descriptor = new SecurityTokenDescriptor
    {
        Issuer = tokenIssuer,
        Audience = tokenAudience,
        Subject = new ClaimsIdentity(
        [
            new Claim(JwtRegisteredClaimNames.Sub, userId),
            new Claim("unique_name", userId),
            new Claim("role", role)
        ]),
        NotBefore = notBefore,
        Expires = expires,
        SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256)
    };
    return new JwtSecurityTokenHandler().CreateEncodedJwt(descriptor);
}

static object CreateJwk(RSA key, string keyId)
{
    var parameters = key.ExportParameters(false);
    return new
    {
        kty = "RSA",
        use = "sig",
        kid = keyId,
        alg = "RS256",
        n = Base64UrlEncoder.Encode(parameters.Modulus),
        e = Base64UrlEncoder.Encode(parameters.Exponent)
    };
}

sealed record TokenRequest(
    string GrantType,
    string? Username = null,
    string? Password = null,
    string? Phone = null,
    string? Code = null,
    string? RefreshToken = null,
    string? ClientType = null,
    string? TokenProfile = null);
sealed record SmsCodeRequest(string? Phone);
sealed record LegacyLoginRequest(string Username, string Password);
sealed record LegacySmsLoginRequest(string? Phone, string Code, string? Role);
