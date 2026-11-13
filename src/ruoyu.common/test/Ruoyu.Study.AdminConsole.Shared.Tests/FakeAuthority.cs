using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.Tokens;

namespace Ruoyu.Study.AdminConsole.Tests;

/// <summary>
/// In-process SignaCore authority (Discovery, JWKS and the token endpoint) for the hosted-login
/// flow, adapted from Ruoyu.Admin's OidcTestAuthority. No network, credential or real key.
/// Each issued code remembers the role its access token will carry.
/// </summary>
internal sealed class FakeAuthority : HttpMessageHandler
{
    internal const string Issuer = "https://identity.example.test";
    internal const string ClientId = "console-test-app";
    internal const string Secret = "fictitious-console-secret";
    internal const string Origin = "https://portal.example.test";
    internal const string RedirectUri = Origin + "/api/console/auth/callback";
    private readonly RSA _rsa = RSA.Create(2048);
    private readonly object _signing = new();
    private readonly ConcurrentDictionary<string, (string Nonce, string Challenge, string? Role)> _codes = [];

    internal bool SupportsLogout { get; init; } = true;

    internal string Code(IDictionary<string, string> authorizeQuery, string? role)
    {
        var code = "fictitious-code-" + Guid.NewGuid().ToString("N");
        _codes[code] = (authorizeQuery["nonce"], authorizeQuery["code_challenge"], role);
        return code;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path == "/.well-known/openid-configuration")
            return Json(JsonSerializer.Serialize(new
            {
                issuer = Issuer,
                authorization_endpoint = Issuer + "/authorize",
                token_endpoint = Issuer + "/token",
                end_session_endpoint = SupportsLogout ? Issuer + "/oauth2/session/end" : null,
                jwks_uri = Issuer + "/keys",
                response_types_supported = new[] { "code" },
                subject_types_supported = new[] { "public" },
                id_token_signing_alg_values_supported = new[] { "RS256" },
                scopes_supported = new[] { "openid", "profile" },
                code_challenge_methods_supported = new[] { "S256" }
            }));
        if (path == "/keys")
        {
            var key = JsonWebKeyConverter.ConvertFromRSASecurityKey(new RsaSecurityKey(_rsa) { KeyId = "test-kid" });
            return Json(JsonSerializer.Serialize(new { keys = new[] { new { kty = "RSA", kid = "test-kid", use = "sig", alg = "RS256", n = key.N, e = key.E } } }));
        }
        if (path != "/token") return new HttpResponseMessage(HttpStatusCode.NotFound);

        var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken))
            .ToDictionary(pair => pair.Key, pair => pair.Value.ToString());
        if (form["client_id"] != ClientId || form["client_secret"] != Secret
            || !form["redirect_uri"].StartsWith(Origin + "/", StringComparison.Ordinal))
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        if (!_codes.TryRemove(form["code"], out var handshake)) return new HttpResponseMessage(HttpStatusCode.BadRequest);
        var challenge = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"])));
        if (challenge != handshake.Challenge) throw new InvalidOperationException("fake.pkce_mismatch");
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var idToken = Sign("JWT", new Dictionary<string, object?>
        {
            ["iss"] = Issuer, ["aud"] = ClientId, ["sub"] = "fake-subject", ["iat"] = now, ["exp"] = now + 300,
            ["nonce"] = handshake.Nonce, ["name"] = "fake-name", ["nickname"] = "fake-admin"
        });
        var access = new Dictionary<string, object?>
        {
            ["iss"] = Issuer, ["aud"] = ClientId, ["sub"] = "fake-subject", ["iat"] = now, ["nbf"] = now - 10, ["exp"] = now + 3600
        };
        if (handshake.Role is not null) access["role"] = handshake.Role;
        return Json(JsonSerializer.Serialize(new
        {
            access_token = Sign("at+jwt", access), token_type = "Bearer", expires_in = 900, id_token = idToken, scope = "openid profile"
        }));
    }

    private string Sign(string type, Dictionary<string, object?> payload)
    {
        var header = JsonSerializer.Serialize(new { alg = "RS256", typ = type, kid = "test-kid" });
        var input = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(header)) + "."
            + WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload)));
        // One RSA instance must not sign concurrently (Ruoyu.Admin issue #63).
        lock (_signing)
            return input + "." + WebEncoders.Base64UrlEncode(_rsa.SignData(Encoding.ASCII.GetBytes(input), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    private static HttpResponseMessage Json(string value) =>
        new(HttpStatusCode.OK) { Content = new StringContent(value, Encoding.UTF8, "application/json") };

    protected override void Dispose(bool disposing)
    {
        if (disposing) _rsa.Dispose();
        base.Dispose(disposing);
    }
}
