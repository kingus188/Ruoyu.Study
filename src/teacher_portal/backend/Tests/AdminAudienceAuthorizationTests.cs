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
using TeacherWebApi.Database;
using Xunit;
using Microsoft.EntityFrameworkCore.Infrastructure;

// The JWT pipeline factories mutate process-wide environment variables that
// Program.cs reads during host build, so test classes must run sequentially.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace TeacherWebApi.Tests;

/// <summary>
/// IKJ8PJ real-pipeline acceptance tests for the Teacher Portal. Tokens are
/// signed with a test signing key and validated by the actual JwtBearer
/// middleware (issuer, signature, lifetime, audience) through WebApplicationFactory.
/// </summary>
public sealed class AdminAudienceAuthorizationTests
{
    private const string Issuer = "http://localhost:5002";
    private const string SharedAudience = "QuantumZhou.microservices";
    private const string AdminAppId = "test-admin-app-id-ikj8pj";
    private static readonly SymmetricSecurityKey SigningKey = new(
        Encoding.UTF8.GetBytes("ikj8pj-teacher-pipeline-signing-key-32"));

    [Fact]
    public async Task AdminEndpoint_AcceptsSharedAudienceAdminTokenAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/teachers", CreateToken(SharedAudience)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
    }

    [Fact]
    public async Task AdminEndpoint_AcceptsConfiguredAdminAppIdAudienceAdminTokenAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/teachers", CreateToken(AdminAppId)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("teacher")]
    [InlineData(null)]
    public async Task AdminEndpoint_RejectsAdminAudienceTokenWithoutAdminRoleAsync(string? role)
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/teachers", CreateToken(AdminAppId, role)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("some-other-app-id")]
    [InlineData("test-teacher-app-id")]
    [InlineData(SharedAudience + "-typo")]
    public async Task AdminEndpoint_RejectsAnyOtherAudienceAsync(string audience)
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/teachers", CreateToken(audience)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_RejectsWrongIssuerAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/teachers", CreateToken(AdminAppId, issuer: "https://untrusted-issuer.example")));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_RejectsWrongSignatureAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();
        var wrongKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes("ikj8pj-teacher-wrong-signing-key-32bytes!"));

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/teachers", CreateToken(AdminAppId, signingKey: wrongKey)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_RejectsExpiredAndEmptyAudienceTokensAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();

        using var expired = await client.SendAsync(CreateRequest(
            "/api/admin/teachers",
            CreateToken(AdminAppId, expires: DateTime.UtcNow.AddMinutes(-2))));
        expired.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);

        using var emptyAudience = await client.SendAsync(CreateRequest(
            "/api/admin/teachers", CreateToken(string.Empty)));
        emptyAudience.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_FailsClosedWhenAdminAudienceIsNotConfiguredAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(adminAudience: null);
        using var client = factory.CreateClient();

        using var rejected = await client.SendAsync(CreateRequest(
            "/api/admin/teachers", CreateToken(AdminAppId)));
        rejected.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);

        // The existing shared-audience path keeps working while unconfigured.
        using var shared = await client.SendAsync(CreateRequest(
            "/api/admin/teachers", CreateToken(SharedAudience)));
        shared.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
    }

    [Fact]
    public async Task PlainAuthorizeEndpoint_RejectsAdminAppIdAudienceTokenAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/homework/" + Guid.NewGuid(), CreateToken(AdminAppId)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    // IKJE0J strict-mode matrix: AdminApiStrictAudience=true narrows the
    // management window to the Admin AppId audience only.
    [Theory]
    [InlineData("admin")]
    [InlineData("teacher")]
    public async Task AdminEndpoint_StrictMode_RejectsSharedAudienceTokenOfAnyRoleAsync(string role)
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId, strict: true);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/teachers", CreateToken(SharedAudience, role)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_StrictMode_AcceptsAdminAppIdAudienceAdminTokenAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId, strict: true);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/teachers", CreateToken(AdminAppId)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("teacher")]
    [InlineData(null)]
    public async Task AdminEndpoint_StrictMode_RejectsAdminAudienceTokenWithoutAdminRoleAsync(string? role)
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId, strict: true);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/teachers", CreateToken(AdminAppId, role)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AdminEndpoint_StrictMode_RejectsWrongIssuerAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId, strict: true);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/teachers", CreateToken(AdminAppId, issuer: "https://untrusted-issuer.example")));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_StrictMode_RejectsWrongSignatureAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId, strict: true);
        using var client = factory.CreateClient();
        var wrongKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes("ikje0j-teacher-wrong-signing-key-32byt"));

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/teachers", CreateToken(AdminAppId, signingKey: wrongKey)));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_StrictMode_RejectsExpiredTokenAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId, strict: true);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(CreateRequest(
            "/api/admin/teachers",
            CreateToken(AdminAppId, expires: DateTime.UtcNow.AddMinutes(-2))));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task StrictMode_KeepsPlainAuthorizeEndpointsOnSharedAudienceAsync()
    {
        using var factory = new AdminAudienceWebApplicationFactory(AdminAppId, strict: true);
        using var client = factory.CreateClient();

        // Plain [Authorize] endpoints keep authenticating through the default
        // shared-audience scheme under strict mode: a shared-audience token
        // passes authentication and is denied by business rules (403), never
        // by the 401 an unauthenticated token would produce.
        using var shared = await client.SendAsync(CreateRequest(
            "/api/homework/" + Guid.NewGuid(), CreateToken(SharedAudience, role: "teacher")));
        shared.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);

        // Admin AppId audience tokens stay rejected on plain endpoints.
        using var adminAudience = await client.SendAsync(CreateRequest(
            "/api/homework/" + Guid.NewGuid(), CreateToken(AdminAppId)));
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
    /// Builds the real Teacher Portal host with the real JWT middleware. Only
    /// the OIDC discovery/JWKS transport is replaced by a static configuration
    /// holding the test signing key; issuer, signature, lifetime and audience
    /// validation run through the production pipeline. The PostgreSQL context
    /// is swapped for EF Core InMemory.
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
            var databaseName = $"teacher_admin_audience_{Guid.NewGuid():N}";

            builder.ConfigureTestServices(services =>
            {
                services.AddHttpClient("IdentityService")
                    .ConfigurePrimaryHttpMessageHandler(() => new Mock<HttpMessageHandler>().Object);

                services.RemoveAll(typeof(IStudentHttpClient));
                services.AddSingleton(new Mock<IStudentHttpClient>().Object);

                services.RemoveAll(typeof(IMistakeHttpClient));
                services.AddSingleton(new Mock<IMistakeHttpClient>().Object);

                services.RemoveAll<DbContextOptions<TeacherDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<TeacherDbContext>>();
                services.AddDbContext<TeacherDbContext>(options => options.UseInMemoryDatabase(databaseName));

                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, UseStaticSigningKeys);
                services.PostConfigure<JwtBearerOptions>(RuoyuAdminApiAuthorization.SchemeName, UseStaticSigningKeys);
            });
        }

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
