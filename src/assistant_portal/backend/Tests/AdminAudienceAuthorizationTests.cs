using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Ruoyu.Study.Common.Authentication;
using Ruoyu.Study.MistakeBff.HttpClients;
using AssistantWebApi.Database;
using Xunit;
using Microsoft.EntityFrameworkCore.Infrastructure;

// The JWT pipeline factories mutate process-wide environment variables that
// Program.cs reads during host build, so test classes must run sequentially
// (the assembly-level attribute in CustomWebApplicationFactory.cs).
namespace AssistantWebApi.Tests;

/// <summary>
/// IKJ8PJ real-pipeline acceptance tests for the Assistant Portal. Tokens are
/// signed with a test signing key and validated by the actual JwtBearer
/// middleware (issuer, signature, lifetime, audience) through WebApplicationFactory.
/// </summary>
public sealed class AdminAudienceAuthorizationTests
{
    private const string Issuer = "http://localhost:5002";
    private const string SharedAudience = "QuantumZhou.microservices";
    private const string AdminAppId = "test-admin-app-id-ikj8pj";
    private static readonly SymmetricSecurityKey SigningKey = new(
        Encoding.UTF8.GetBytes("ikj8pj-assistant-pipeline-signing-key32"));

    [Fact]
    public async Task AdminEndpoint_AcceptsSharedAudienceAdminTokenAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/assistants", CreateToken(SharedAudience)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
    }

    [Fact]
    public async Task AdminEndpoint_AcceptsConfiguredAdminAppIdAudienceAdminTokenAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/assistants", CreateToken(AdminAppId)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("assistant")]
    [InlineData(null)]
    public async Task AdminEndpoint_RejectsAdminAudienceTokenWithoutAdminRoleAsync(string? role)
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/assistants", CreateToken(AdminAppId, role)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("some-other-app-id")]
    [InlineData("test-assistant-app-id")]
    [InlineData(SharedAudience + "-typo")]
    public async Task AdminEndpoint_RejectsAnyOtherAudienceAsync(string audience)
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/assistants", CreateToken(audience)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_RejectsWrongIssuerAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/assistants", CreateToken(AdminAppId, issuer: "https://untrusted-issuer.example")));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_RejectsWrongSignatureAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();
        var wrongKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes("ikj8pj-assistant-wrong-key-32bytes-padd!"));

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/assistants", CreateToken(AdminAppId, signingKey: wrongKey)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_RejectsExpiredAndEmptyAudienceTokensAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();

        using var expired = await client.SendAsync(CreateRequest(
            "/api/admin/assistants",
            CreateToken(AdminAppId, expires: DateTime.UtcNow.AddMinutes(-2))));
        expired.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);

        using var emptyAudience = await client.SendAsync(CreateRequest(
            "/api/admin/assistants", CreateToken(string.Empty)));
        emptyAudience.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_FailsClosedWhenAdminAudienceIsNotConfiguredAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(adminAudience: null);
        using var client = factory.CreateClient();

        using var rejected = await client.SendAsync(CreateRequest(
            "/api/admin/assistants", CreateToken(AdminAppId)));
        rejected.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);

        // The existing shared-audience path keeps working while unconfigured.
        using var shared = await client.SendAsync(CreateRequest(
            "/api/admin/assistants", CreateToken(SharedAudience)));
        shared.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
    }

    [Fact]
    public async Task PlainAuthorizeEndpoint_RejectsAdminAppIdAudienceTokenAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/mistake/pending-items", CreateToken(AdminAppId)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    // IKJE0J strict-mode matrix: AdminApiStrictAudience=true narrows the
    // management window to the Admin AppId audience only.
    [Theory]
    [InlineData("admin")]
    [InlineData("assistant")]
    public async Task AdminEndpoint_StrictMode_RejectsSharedAudienceTokenOfAnyRoleAsync(string role)
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId, strict: true);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/assistants", CreateToken(SharedAudience, role)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_StrictMode_AcceptsAdminAppIdAudienceAdminTokenAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId, strict: true);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/assistants", CreateToken(AdminAppId)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("assistant")]
    [InlineData(null)]
    public async Task AdminEndpoint_StrictMode_RejectsAdminAudienceTokenWithoutAdminRoleAsync(string? role)
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId, strict: true);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/assistants", CreateToken(AdminAppId, role)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AdminEndpoint_StrictMode_RejectsWrongIssuerAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId, strict: true);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/assistants", CreateToken(AdminAppId, issuer: "https://untrusted-issuer.example")));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_StrictMode_RejectsWrongSignatureAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId, strict: true);
        using var client = factory.CreateClient();
        var wrongKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes("ikje0j-assistant-wrong-key-32bytes-pad"));

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/assistants", CreateToken(AdminAppId, signingKey: wrongKey)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_StrictMode_RejectsExpiredTokenAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId, strict: true);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/assistants",
            CreateToken(AdminAppId, expires: DateTime.UtcNow.AddMinutes(-2))));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task StrictMode_KeepsPlainAuthorizeEndpointsOnSharedAudienceAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId, strict: true);
        using var client = factory.CreateClient();
        // The shared review endpoints also require a registered assistant (IKMFVO).
        factory.Services.GetRequiredService<AssistantDbService>().AddAssistantByUserId("user-1", new List<int>());

        // Plain [Authorize] endpoints keep authenticating through the default
        // shared-audience scheme under strict mode: a shared-audience token of a
        // registered assistant with no reviewer subjects gets the empty-list 200,
        // while the Admin AppId audience token stays unauthenticated (401).
        using var shared = await client.SendAsync(CreateRequest(
            "/api/mistake/pending-items", CreateToken(SharedAudience, role: "assistant")));
        shared.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);

        using var adminAudience = await client.SendAsync(CreateRequest(
            "/api/mistake/pending-items", CreateToken(AdminAppId)));
        adminAudience.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AnonymousHealthEndpoint_StaysReachableWithoutTokenAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
    }

    private static HttpRequestMessage CreateRequest(string path, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    internal static string CreateToken(
        string audience,
        string? role = "admin",
        string issuer = Issuer,
        SecurityKey? signingKey = null,
        DateTime? expires = null)
    {
        var now = DateTime.UtcNow;
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, "user-1"),
            new("unique_name", "admin-user")
        };
        if (role is not null)
        {
            claims.Add(new Claim("role", role));
        }
        var token = new JwtSecurityToken(
            issuer,
            audience,
            claims,
            notBefore: (expires ?? now.AddMinutes(5)).AddMinutes(-10),
            expires: expires ?? now.AddMinutes(5),
            signingCredentials: new SigningCredentials(signingKey ?? SigningKey, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>
    /// Builds the real Assistant Portal host with the real JWT middleware
    /// (unlike CustomWebApplicationFactory, authentication is NOT replaced by
    /// TestAuthHandler). Only the OIDC discovery/JWKS transport is replaced by
    /// a static configuration holding the test signing key; issuer, signature,
    /// lifetime and audience validation run through the production pipeline.
    /// </summary>
    internal sealed class AdminAudienceWebApplicationFactory : WebApplicationFactory<Program>
    {
        public AdminAudienceWebApplicationFactory(string? adminAudience, bool strict = false)
        {
            // Program.cs captures configuration during host build; environment
            // variables have the highest priority and tests run sequentially.
            // strict=false explicitly clears the variable so strict tests can
            // never leak into non-strict factories within this process.
            Environment.SetEnvironmentVariable("IdentityService__AdminAudience", adminAudience);
            Environment.SetEnvironmentVariable(
                "IdentityService__AdminApiStrictAudience", strict ? "true" : null);
        }

        protected override void Dispose(bool disposing)
        {
            // Strict mode without an admin audience fails host startup, so the
            // strict switch must never leak into hosts built by later tests.
            Environment.SetEnvironmentVariable("IdentityService__AdminApiStrictAudience", null);
            base.Dispose(disposing);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            var databaseName = $"assistant_admin_audience_{Guid.NewGuid():N}";

            builder.ConfigureTestServices(services =>
            {
                services.AddHttpClient("IdentityService")
                    .ConfigurePrimaryHttpMessageHandler(() => MockIdentityHttpHandler.Object);

                services.RemoveAll(typeof(IStudentHttpClient));
                services.AddSingleton(new Mock<IStudentHttpClient>().Object);

                services.RemoveAll(typeof(IMistakeHttpClient));
                services.AddSingleton(new Mock<IMistakeHttpClient>().Object);

                services.RemoveAll<DbContextOptions<AssistantDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<AssistantDbContext>>();
                services.AddDbContext<AssistantDbContext>(options => options.UseInMemoryDatabase(databaseName));

                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, UseStaticSigningKeys);
                services.PostConfigure<JwtBearerOptions>(RuoyuAdminApiAuthorization.SchemeName, UseStaticSigningKeys);
            });
        }

        public Mock<HttpMessageHandler> MockIdentityHttpHandler { get; } = new();

        private static void UseStaticSigningKeys(JwtBearerOptions options)
        {
            var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
            configuration.SigningKeys.Add(SigningKey);
            options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            options.Authority = Issuer;
            options.RequireHttpsMetadata = false;
        }
    }
}
