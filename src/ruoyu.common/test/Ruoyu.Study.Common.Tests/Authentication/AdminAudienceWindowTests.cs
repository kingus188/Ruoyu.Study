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
/// IKJE0J adds the AdminApiStrictAudience tightening switch coverage:
/// policy scheme selection, startup validation and configuration binding.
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
    public void AdminScheme_AcceptsEachListedAudienceExactly()
    {
        // ADR-0030: Ruoyu.Admin's ADMIN app and the Portal console apps are listed together.
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["IdentityService:AdminAudience"] = $" {AdminAppId}, user-console-app ;teacher-console-app "
        });

        var parameters = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(RuoyuAdminApiAuthorization.SchemeName).TokenValidationParameters.Clone();
        parameters.IssuerSigningKeys = [SigningKey];

        parameters.ValidAudiences.Should().Equal(AdminAppId, "user-console-app", "teacher-console-app");
        foreach (var audience in new[] { AdminAppId, "user-console-app", "teacher-console-app" })
        {
            new JwtSecurityTokenHandler().ValidateToken(CreateToken(audience), parameters, out _);
        }
        foreach (var audience in new[] { SharedAudience, "user-console", "USER-CONSOLE-APP", $"{AdminAppId},user-console-app" })
        {
            var act = () => new JwtSecurityTokenHandler().ValidateToken(CreateToken(audience), parameters, out _);
            act.Should().Throw<SecurityTokenValidationException>();
        }
    }

    [Fact]
    public void StrictMode_WithOnlySeparators_FailsAtStartup()
    {
        var act = () => BuildProvider(new Dictionary<string, string?>
        {
            ["IdentityService:AdminAudience"] = " , ;",
            ["IdentityService:AdminApiStrictAudience"] = "true",
        });

        act.Should().Throw<OptionsValidationException>();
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

    [Fact]
    public async Task Policy_StrictModeRegistersOnlyAdminAudienceScheme()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["IdentityService:AdminAudience"] = AdminAppId,
            ["IdentityService:AdminApiStrictAudience"] = "true"
        });

        var policy = await GetPolicyAsync(provider);

        policy.Should().NotBeNull();
        policy!.AuthenticationSchemes.Should().Equal(RuoyuAdminApiAuthorization.SchemeName);
        GetAllowedRoles(policy).Should().Equal("admin");
    }

    [Fact]
    public async Task Policy_ExplicitStrictFalseKeepsCurrentDualSchemeSet()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["IdentityService:AdminAudience"] = AdminAppId,
            ["IdentityService:AdminApiStrictAudience"] = "false"
        });

        var policy = await GetPolicyAsync(provider);

        policy.Should().NotBeNull();
        policy!.AuthenticationSchemes.Should().ContainInOrder(
            JwtBearerDefaults.AuthenticationScheme,
            RuoyuAdminApiAuthorization.SchemeName);
    }

    [Fact]
    public void StrictMode_WithoutAdminAudienceFailsAtStartupReferencingConfigKeysOnly()
    {
        foreach (var value in new string?[] { null, "", " " })
        {
            var values = new Dictionary<string, string?>
            {
                ["IdentityService:AdminApiStrictAudience"] = "true"
            };
            if (value is not null)
            {
                values["IdentityService:AdminAudience"] = value;
            }

            var act = () => BuildProvider(values);

            var exception = act.Should().Throw<OptionsValidationException>().Which;
            exception.Failures.Should().ContainSingle();
            var message = exception.Failures.Single();
            message.Should().Contain("IdentityService:AdminApiStrictAudience");
            message.Should().Contain("IdentityService:AdminAudience");
            // The failure message must reference configuration keys only and
            // never leak any configured trust value.
            message.Should().NotContain(Issuer)
                .And.NotContain(SharedAudience)
                .And.NotContain(AdminAppId);
        }
    }

    [Fact]
    public async Task StrictMode_BindsThroughEnvironmentVariableForm()
    {
        // Deployment surfaces the switch as the environment variable
        // IdentityService__AdminApiStrictAudience; the environment provider
        // must translate it into the section key the options bind reads.
        Environment.SetEnvironmentVariable("IdentityService__AdminApiStrictAudience", "true");
        try
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["IdentityService:Authority"] = Issuer,
                    ["IdentityService:Issuer"] = Issuer,
                    ["IdentityService:Audience"] = SharedAudience,
                    ["IdentityService:RequireHttpsMetadata"] = "true",
                    ["IdentityService:AdminAudience"] = AdminAppId
                })
                .AddEnvironmentVariables()
                .Build();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddRuoyuAdminAudienceJwtBearer(configuration);
            using var provider = services.BuildServiceProvider();

            var policy = await GetPolicyAsync(provider);

            policy.Should().NotBeNull();
            policy!.AuthenticationSchemes.Should().Equal(RuoyuAdminApiAuthorization.SchemeName);
        }
        finally
        {
            Environment.SetEnvironmentVariable("IdentityService__AdminApiStrictAudience", null);
        }
    }

    private static async Task<AuthorizationPolicy?> GetPolicyAsync(ServiceProvider provider)
    {
        var policyProvider = provider.GetRequiredService<IAuthorizationPolicyProvider>();
        return await policyProvider.GetPolicyAsync(RuoyuAdminApiAuthorization.PolicyName);
    }

    private static IEnumerable<string> GetAllowedRoles(AuthorizationPolicy policy)
    {
        // The roles requirement type is only type-forwarded in the .NET 8
        // shared-framework ref assembly (runtime namespace ...Authorization.
        // Infrastructure), so assert through reflection instead of a
        // compile-time dependency.
        var rolesRequirement = policy.Requirements.SingleOrDefault(r =>
            r.GetType().FullName!.EndsWith(".RolesAuthorizationRequirement", StringComparison.Ordinal));
        rolesRequirement.Should().NotBeNull();
        return (IEnumerable<string>)rolesRequirement!.GetType()
            .GetProperty("AllowedRoles")!.GetValue(rolesRequirement)!;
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
