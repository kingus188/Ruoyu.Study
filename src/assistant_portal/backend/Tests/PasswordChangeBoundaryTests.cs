using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Xunit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using AssistantWebApi.Database;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace AssistantWebApi.Tests;

public sealed class PasswordChangeBoundaryTests
{
    private const string Issuer = "http://localhost:5002";
    private const string Audience = "QuantumZhou.microservices";
    private static readonly SymmetricSecurityKey Key = new(Encoding.UTF8.GetBytes("ikm9xm-assistant-test-signing-key-at-least-32"));

    [Theory]
    [InlineData("anonymous")]
    [InlineData("signature")]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("admin-audience")]
    [InlineData("expired")]
    public async Task DefaultJwtValidationRejectsInvalidTokensBeforeOutboundCallAsync(string invalid)
    {
        using var factory = new PasswordFactory();
        using var client = factory.CreateClient();
        using var response = await client.SendAsync(Request(invalid == "anonymous" ? null : Token("Password", invalid)));
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        factory.Handler.Calls.Should().Be(0);
    }

    [Theory]
    [InlineData("Sms")]
    [InlineData("RefreshToken")]
    [InlineData("WeChat")]
    [InlineData("LDAP")]
    [InlineData("password")]
    [InlineData("PASSWORD")]
    [InlineData("unknown")]
    [InlineData(null)]
    public async Task ValidJwtRequiresExactPasswordClaimAsync(string? method)
    {
        using var factory = new PasswordFactory();
        using var client = factory.CreateClient();
        using var response = await client.SendAsync(Request(Token(method)));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("code").GetString().Should().Be("PASSWORD_CHANGE_NOT_ALLOWED");
        factory.Handler.Calls.Should().Be(0);
    }

    [Fact]
    public async Task PasswordJwtActivatesSharedControllerWithNoStaffRoleAndForwardsOnlyItsCredentialsAsync()
    {
        using var factory = new PasswordFactory();
        using var client = factory.CreateClient();
        var token = Token("Password");
        using var response = await client.SendAsync(Request(token));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("success").GetBoolean().Should().BeTrue();
        json.RootElement.GetProperty("code").GetString().Should().Be("PASSWORD_CHANGED");
        factory.Handler.Calls.Should().Be(1);
        factory.Handler.Bearer.Should().Be(token);
        using var sent = JsonDocument.Parse(factory.Handler.Body!);
        sent.RootElement.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("currentPassword", "newPassword");
        sent.RootElement.GetProperty("currentPassword").GetString().Should().Be(" current-canary ");
        sent.RootElement.GetProperty("newPassword").GetString().Should().Be(" new-canary ");
    }

    [Theory]
    [InlineData("{}", "application/json", 400, "PASSWORD_REQUIRED")]
    [InlineData("{\"currentPassword\":null,\"newPassword\":null}", "application/json", 400, "PASSWORD_REQUIRED")]
    [InlineData("{", "application/json", 400, null)]
    [InlineData("{\"newPassword\":1}", "application/json", 400, null)]
    [InlineData("{}", "text/plain", 415, null)]
    public async Task BoundAndUnboundInputErrorsAreUncacheableAndNeverCallIdentityAsync(
        string body, string media, int status, string? code)
    {
        using var factory = new PasswordFactory();
        using var client = factory.CreateClient();
        using var request = Request(Token("Password"));
        request.Content = new StringContent(body, Encoding.UTF8, media);
        using var response = await client.SendAsync(request);
        ((int)response.StatusCode).Should().Be(status);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        if (code != null)
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            json.RootElement.GetProperty("code").GetString().Should().Be(code);
        }
        factory.Handler.Calls.Should().Be(0);
    }

    private static HttpRequestMessage Request(string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/change-password")
        {
            Content = new StringContent("{\"currentPassword\":\" current-canary \",\"newPassword\":\" new-canary \",\"userId\":\"forged\",\"authMethod\":\"Password\",\"role\":\"admin\"}", Encoding.UTF8, "application/json")
        };
        if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private static string Token(string? method, string? invalid = null)
    {
        var claims = new List<Claim> { new("sub", "signed-account") };
        if (method != null) claims.Add(new Claim("auth_method", method));
        var expires = DateTime.UtcNow.AddMinutes(invalid == "expired" ? -5 : 5);
        var token = new JwtSecurityToken(invalid == "issuer" ? "https://wrong.invalid" : Issuer,
            invalid == "audience" ? "another-app" : invalid == "admin-audience" ? "test-admin-app" : Audience,
            claims, expires.AddMinutes(-10), expires,
            new SigningCredentials(invalid == "signature"
                ? new SymmetricSecurityKey(Encoding.UTF8.GetBytes("ikm9xm-wrong-signature-32-characters")) : Key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed class PasswordFactory : WebApplicationFactory<Program>
    {
        public PasswordHandler Handler { get; } = new();
        private readonly Dictionary<string, string?> _previous = new();

        public PasswordFactory()
        {
            foreach (var pair in new Dictionary<string, string?>
            {
                ["CONSUL_HOST"] = "127.0.0.1", ["CONSUL_PORT"] = "1",
                ["CONSUL_TIMEOUT_MS"] = "30", ["CONSUL_RETRY_COUNT"] = "0", ["CONSUL_ENABLE_CACHE"] = "false",
                ["IdentityService__AppId"] = "test-app-id", ["IdentityService__AppSecret"] = "test-app-secret",
                ["IdentityService__Authority"] = Issuer, ["IdentityService__Issuer"] = Issuer,
                ["IdentityService__Audience"] = Audience, ["IdentityService__RequireHttpsMetadata"] = "false",
                ["IdentityService__AdminAudience"] = "test-admin-app", ["IdentityService__AdminApiStrictAudience"] = null,
                ["PostgreSql__Host"] = "localhost", ["PostgreSql__Port"] = "5432", ["PostgreSql__Username"] = "postgres",
                ["PostgreSql__Password"] = "test-only", ["Database__Name"] = "inmemory-password"
            })
            {
                _previous[pair.Key] = Environment.GetEnvironmentVariable(pair.Key);
                Environment.SetEnvironmentVariable(pair.Key, pair.Value);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            foreach (var pair in _previous) Environment.SetEnvironmentVariable(pair.Key, pair.Value);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            servicesDatabaseName = "password_assistant_" + Guid.NewGuid().ToString("N");
            builder.ConfigureTestServices(services =>
            {
                services.AddHttpClient(IdentityPasswordChangeClient.HttpClientName)
                    .ConfigurePrimaryHttpMessageHandler(() => Handler);
                services.RemoveAll<DbContextOptions<AssistantDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<AssistantDbContext>>();
                services.AddDbContext<AssistantDbContext>(options => options.UseInMemoryDatabase(servicesDatabaseName));
                // Keep production issuer, audience, lifetime and signature checks; replace discovery transport only.
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                {
                    var config = new OpenIdConnectConfiguration { Issuer = Issuer };
                    config.SigningKeys.Add(Key);
                    options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(config);
                });
            });
        }
        private string servicesDatabaseName = string.Empty;
    }

    private sealed class PasswordHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public string? Bearer { get; private set; }
        public string? Body { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            Bearer = request.Headers.Authorization!.Parameter;
            Body = await request.Content!.ReadAsStringAsync(ct);
            request.Headers.Contains("X-Admin-AppId").Should().BeFalse();
            request.Headers.Contains("X-Admin-AppSecret").Should().BeFalse();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"success\":true}") };
        }
    }
}
