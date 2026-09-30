using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Ruoyu.Study.Common.Authentication;
using Xunit;

namespace Ruoyu.Study.Common.Tests.Authentication;

/// <summary>
/// IKJ8PJ unit coverage for the controlled Admin AppId audience window:
/// exact-match audience resolution, fail-closed unconfigured behavior,
/// configuration sources and the shared-scheme authorization policy.
/// </summary>
public sealed class AdminAudienceWindowTests
{
    private const string Issuer = "https://identity.test.ruoyu.study";
    private const string SharedAudience = "QuantumZhou.microservices";
    private const string AdminAppId = "test-admin-app-id";
    private static readonly SymmetricSecurityKey SigningKey = new(
        Encoding.UTF8.GetBytes("admin-audience-test-signing-key-32b"));

    [Fact]
    public void Factory_NullOverrideKeepsSharedAudience_EmptyOverrideRejectsEverything()
    {
        var options = CreateOptions();

        var shared = IdentityTokenValidationParametersFactory.Create(options);
        shared.ValidAudience.Should().Be(SharedAudience);

        var admin = IdentityTokenValidationParametersFactory.Create(options, audienceOverride: string.Empty);
        admin.ValidAudience.Should().BeEmpty();
        admin.ValidateAudience.Should().BeTrue();

        var exact = IdentityTokenValidationParametersFactory.Create(options, audienceOverride: $" {AdminAppId} ");
        exact.ValidAudience.Should().Be(AdminAppId);
    }

    [Fact]
    public void Factory_EmptyOverrideFailsClosedForAnyToken()
    {
        var parameters = IdentityTokenValidationParametersFactory.Create(
            CreateOptions(), signingKeys: [SigningKey], audienceOverride: string.Empty);

        var act = () => new JwtSecurityTokenHandler().ValidateToken(CreateToken(AdminAppId), parameters, out _);

        act.Should().Throw<SecurityTokenValidationException>();
    }

    [Fact]
    public void AdminScheme_UsesConfiguredAdminAudienceAndKeepsSharedTrustRules()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["IdentityService:AdminAudience"] = AdminAppId
        });

        var scheme = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(RuoyuAdminApiAuthorization.SchemeName);

        scheme.TokenValidationParameters.ValidAudience.Should().Be(AdminAppId);
        scheme.TokenValidationParameters.ValidIssuers.Should().Equal(Issuer);
        scheme.TokenValidationParameters.ValidateLifetime.Should().BeTrue();
        scheme.TokenValidationParameters.RequireExpirationTime.Should().BeTrue();
        scheme.TokenValidationParameters.ValidateIssuer.Should().BeTrue();
        scheme.TokenValidationParameters.ValidateIssuerSigningKey.Should().BeTrue();
    }

    [Fact]
    public void AdminScheme_UnconfiguredOrWhitespaceFailsClosed()
    {
        foreach (var value in new string?[] { null, "", " " })
        {
            using var provider = BuildProvider(value is null
                ? []
                : new Dictionary<string, string?> { ["IdentityService:AdminAudience"] = value });

            var scheme = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
                .Get(RuoyuAdminApiAuthorization.SchemeName);

            scheme.TokenValidationParameters.ValidAudience.Should().BeEmpty();
            scheme.TokenValidationParameters.ValidateAudience.Should().BeTrue();
        }
    }

    [Fact]
    public void AdminScheme_FallsBackToDeployTestIdentityAppIdAdmin()
    {
        // Production hosts surface the IDENTITY_APP_ID_ADMIN process variable
        // through the standard environment configuration provider; assert the
        // extension reads that exact configuration key when AdminAudience is
        // not set.
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["IDENTITY_APP_ID_ADMIN"] = AdminAppId
        });

        var scheme = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(RuoyuAdminApiAuthorization.SchemeName);

        scheme.TokenValidationParameters.ValidAudience.Should().Be(AdminAppId);
    }

    [Fact]
    public void AdminScheme_NeverTakesAudienceFromAppIdOrAppSecret()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["IdentityService:AppId"] = "portal-app-id",
            ["IdentityService:AppSecret"] = "portal-app-secret"
        });

        var scheme = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(RuoyuAdminApiAuthorization.SchemeName);

        scheme.TokenValidationParameters.ValidAudience.Should().BeEmpty();
    }

    [Fact]
    public async Task Policy_AcceptsBothSchemesAndStillRequiresAdminRole()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["IdentityService:AdminAudience"] = AdminAppId
        });

        var policyProvider = provider.GetRequiredService<IAuthorizationPolicyProvider>();
        var policy = await policyProvider.GetPolicyAsync(RuoyuAdminApiAuthorization.PolicyName);

        policy.Should().NotBeNull();
        policy!.AuthenticationSchemes.Should().ContainInOrder(
            JwtBearerDefaults.AuthenticationScheme,
            RuoyuAdminApiAuthorization.SchemeName);
        // The roles requirement type is only type-forwarded in the .NET 8
        // shared-framework ref assembly (runtime namespace ...Authorization.
        // Infrastructure), so assert through reflection instead of a
        // compile-time dependency.
        var rolesRequirement = policy.Requirements.SingleOrDefault(r =>
            r.GetType().FullName!.EndsWith(".RolesAuthorizationRequirement", StringComparison.Ordinal));
        rolesRequirement.Should().NotBeNull();
        var allowedRoles = (IEnumerable<string>)rolesRequirement!.GetType()
            .GetProperty("AllowedRoles")!.GetValue(rolesRequirement)!;
        allowedRoles.Should().Equal("admin");
    }

    private static ServiceProvider BuildProvider(IEnumerable<KeyValuePair<string, string?>> identityValues)
    {
        var values = new Dictionary<string, string?>
        {
            ["IdentityService:Authority"] = Issuer,
            ["IdentityService:Issuer"] = Issuer,
            ["IdentityService:Audience"] = SharedAudience,
            ["IdentityService:RequireHttpsMetadata"] = "true"
        };
        foreach (var (key, value) in identityValues)
        {
            // Callers pass exact configuration keys, including the deploy-test
            // IDENTITY_APP_ID_ADMIN fallback key.
            values[key] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddRuoyuAdminAudienceJwtBearer(configuration);
        return services.BuildServiceProvider();
    }

    private static IdentityAuthenticationOptions CreateOptions() => new()
    {
        Authority = Issuer,
        Issuer = Issuer,
        Audience = SharedAudience,
        RequireHttpsMetadata = true,
        ClockSkewSeconds = 30
    };

    private static string CreateToken(
        string audience,
        SecurityKey? signingKey = null,
        string issuer = Issuer)
    {
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            issuer,
            audience,
            [
                new Claim(JwtRegisteredClaimNames.Sub, "user-1"),
                new Claim("role", "admin")
            ],
            now.AddSeconds(-1),
            now.AddMinutes(5),
            new SigningCredentials(signingKey ?? SigningKey, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
