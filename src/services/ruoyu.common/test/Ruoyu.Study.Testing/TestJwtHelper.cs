using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace Ruoyu.Study.Testing;

/// <summary>
/// 测试 JWT 生成辅助工具，使用固定 RSA 密钥签发。
/// </summary>
public static class TestJwtHelper
{
    private static readonly RSA Rsa = RSA.Create(2048);
    private static readonly RsaSecurityKey RsaSecurityKey = new(Rsa);
    private static readonly SigningCredentials SigningCredentials = new(RsaSecurityKey, SecurityAlgorithms.RsaSha256);

    /// <summary>固定签发者</summary>
    public const string Issuer = "Ruoyu.Study.Testing";

    /// <summary>固定受众</summary>
    public const string Audience = "Ruoyu.Study";

    /// <summary>获取 JWKS 公钥（用于 Mock Identity 的 .well-known/jwks.json 端点）</summary>
    public static string GetJwksJson()
    {
        var parameters = Rsa.ExportParameters(false);
        var modulus = Convert.ToBase64String(parameters.Modulus!);
        var exponent = Convert.ToBase64String(parameters.Exponent!);
        var keyId = "test-key-1";

        return $$"""
        {
          "keys": [
            {
              "kty": "RSA",
              "use": "sig",
              "kid": "{{keyId}}",
              "alg": "RS256",
              "n": "{{modulus}}",
              "e": "{{exponent}}"
            }
          ]
        }
        """;
    }

    /// <summary>生成测试 JWT</summary>
    public static string GenerateToken(IEnumerable<Claim>? claims = null, TimeSpan? expiry = null)
    {
        var tokenExpiry = expiry ?? TimeSpan.FromHours(1);
        var now = DateTime.UtcNow;

        var tokenClaims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Iss, Issuer),
            new(JwtRegisteredClaimNames.Aud, Audience),
            new(JwtRegisteredClaimNames.Iat, new DateTimeOffset(now).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
            new(JwtRegisteredClaimNames.Nbf, new DateTimeOffset(now).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
            new(JwtRegisteredClaimNames.Exp, new DateTimeOffset(now.Add(tokenExpiry)).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
        };

        if (claims != null)
            tokenClaims.AddRange(claims);

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            SigningCredentials = SigningCredentials,
            Subject = new ClaimsIdentity(tokenClaims),
            Expires = now.Add(tokenExpiry),
        };

        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateEncodedJwt(tokenDescriptor);
        return token;
    }

    /// <summary>获取 TokenValidationParameters（用于验证测试 JWT）</summary>
    public static TokenValidationParameters GetValidationParameters()
    {
        return new TokenValidationParameters
        {
            ValidIssuer = Issuer,
            ValidAudience = Audience,
            IssuerSigningKey = RsaSecurityKey,
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
        };
    }
}
