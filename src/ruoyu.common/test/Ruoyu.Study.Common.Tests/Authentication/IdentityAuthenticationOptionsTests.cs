using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Ruoyu.Study.Common.Authentication;
using Xunit;

namespace Ruoyu.Study.Common.Tests.Authentication;

public sealed class IdentityAuthenticationOptionsTests
{
    private const string NewIssuer = "https://identity.test.ruoyu.study";
    private const string OldIssuer = "QuantumZhou.Identity";
    private const string Audience = "QuantumZhou.microservices";
    private static readonly SymmetricSecurityKey SigningKey = new(
        Encoding.UTF8.GetBytes("integration-test-signing-key-at-least-32-bytes"));

    [Fact]
    public void GetValidIssuers_TrimsRemovesEmptyAndDeduplicates()
    {
        var options = CreateOptions();
        options.AdditionalValidIssuers = [" ", OldIssuer, OldIssuer, $" {NewIssuer} "];

        options.GetValidIssuers().Should().Equal(NewIssuer, OldIssuer);
    }

    [Theory]
    [InlineData("Authority")]
    [InlineData("Issuer")]
    [InlineData("Audience")]
    public void Validator_RejectsMissingRequiredTrustField(string field)
    {
        var options = CreateOptions();
        typeof(IdentityAuthenticationOptions).GetProperty(field)!.SetValue(options, string.Empty);

        Validate(options).Failed.Should().BeTrue();
    }

    [Fact]
    public void Validator_AllowsHttpOnlyWithExplicitMetadataOptIn()
    {
        var options = CreateOptions();
        options.Authority = "http://identity.test";
        options.Issuer = "http://identity.test";

        Validate(options).Failed.Should().BeTrue();

        options.RequireHttpsMetadata = false;
        Validate(options).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Validator_DoesNotInferDeploymentZoneFromEnvironmentOrHost()
    {
        var options = CreateOptions();
        options.Authority = "http://identity.internal:5002";
        options.Issuer = "http://identity.internal:5002";
        options.RequireHttpsMetadata = false;

        Validate(options).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Validator_RequiresExplicitOptInForHttpIssuerWithHttpsAuthority()
    {
        var options = CreateOptions();
        options.Issuer = "http://identity.internal:5002";

        Validate(options).Failed.Should().BeTrue();

        options.RequireHttpsMetadata = false;
        Validate(options).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("QuantumZhou.Identity")]
    [InlineData("ftp://identity.test")]
    public void Validator_RejectsNonUrlCanonicalIssuer(string issuer)
    {
        var options = CreateOptions();
        options.Issuer = issuer;

        Validate(options).Failed.Should().BeTrue();
    }

    [Fact]
    public void Factory_AcceptsConfiguredNewAndLegacyIssuers()
    {
        var options = CreateOptions();
        options.AdditionalValidIssuers = [OldIssuer];
        var parameters = IdentityTokenValidationParametersFactory.Create(options, [SigningKey]);

        ValidateToken(CreateToken(NewIssuer), parameters).Identity!.IsAuthenticated.Should().BeTrue();
        ValidateToken(CreateToken(OldIssuer), parameters).Identity!.IsAuthenticated.Should().BeTrue();
    }

    [Theory]
    [InlineData("https://untrusted-issuer.example", Audience)]
    [InlineData(NewIssuer, "wrong-audience")]
    public void Factory_RejectsWrongIssuerOrAudience(string issuer, string audience)
    {
        var parameters = IdentityTokenValidationParametersFactory.Create(CreateOptions(), [SigningKey]);

        var act = () => ValidateToken(CreateToken(issuer, audience), parameters);

        act.Should().Throw<SecurityTokenValidationException>();
    }

    [Fact]
    public void Factory_RejectsWrongSignatureExpiredAndNotYetValidTokens()
    {
        var parameters = IdentityTokenValidationParametersFactory.Create(CreateOptions(), [SigningKey]);
        var wrongKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes("another-test-signing-key-at-least-32-bytes"));

        Action wrongSignature = () => ValidateToken(CreateToken(NewIssuer, signingKey: wrongKey), parameters);
        Action expired = () => ValidateToken(
            CreateToken(NewIssuer, notBefore: DateTime.UtcNow.AddMinutes(-10), expires: DateTime.UtcNow.AddMinutes(-2)),
            parameters);
        Action notYetValid = () => ValidateToken(
            CreateToken(NewIssuer, notBefore: DateTime.UtcNow.AddMinutes(2), expires: DateTime.UtcNow.AddMinutes(10)),
            parameters);

        wrongSignature.Should().Throw<SecurityTokenInvalidSignatureException>();
        expired.Should().Throw<SecurityTokenExpiredException>();
        notYetValid.Should().Throw<SecurityTokenNotYetValidException>();
    }

    [Fact]
    public void MappingModes_PreservePortalAndDocLibraryClaims()
    {
        var parameters = IdentityTokenValidationParametersFactory.Create(
            CreateOptions(),
            [SigningKey],
            nameClaimType: "unique_name",
            roleClaimType: "role");
        var token = CreateToken(NewIssuer);

        var portalHandler = new JwtSecurityTokenHandler { MapInboundClaims = true };
        var portal = portalHandler.ValidateToken(token, parameters, out _);
        var rawHandler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var raw = rawHandler.ValidateToken(token, parameters, out _);

        portal.FindFirst(ClaimTypes.NameIdentifier)?.Value.Should().Be("user-1");
        portal.FindFirst(ClaimTypes.Role)?.Value.Should().Be("admin");
        raw.FindFirst("sub")?.Value.Should().Be("user-1");
        raw.FindFirst("unique_name")?.Value.Should().Be("admin-user");
        raw.FindFirst("role")?.Value.Should().Be("admin");
    }

    [Fact]
    public async Task CookieConsumer_UsesCookieOnlyWhenAuthorizationHeaderIsAbsent()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["IdentityService:Authority"] = NewIssuer,
                ["IdentityService:Issuer"] = NewIssuer,
                ["IdentityService:Audience"] = Audience,
                ["IdentityService:RequireHttpsMetadata"] = "true"
            })
            .Build();
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(value => value.EnvironmentName).Returns(Environments.Production);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddRuoyuJwtBearer(
            configuration,
            environment.Object,
            consumer => consumer.AccessTokenCookieName = "auth-cookie");
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);

        var cookieOnly = CreateMessageReceivedContext(options);
        cookieOnly.HttpContext.Request.Headers.Cookie = "auth-cookie=cookie-token";
        await options.Events.OnMessageReceived(cookieOnly);

        var headerAndCookie = CreateMessageReceivedContext(options);
        headerAndCookie.HttpContext.Request.Headers.Authorization = "Bearer header-token";
        headerAndCookie.HttpContext.Request.Headers.Cookie = "auth-cookie=cookie-token";
        await options.Events.OnMessageReceived(headerAndCookie);

        cookieOnly.Token.Should().Be("cookie-token");
        headerAndCookie.Token.Should().BeNull();
    }

    private static IdentityAuthenticationOptions CreateOptions() => new()
    {
        Authority = NewIssuer,
        Issuer = NewIssuer,
        Audience = Audience,
        RequireHttpsMetadata = true,
        ClockSkewSeconds = 30
    };

    private static ValidateOptionsResult Validate(IdentityAuthenticationOptions options)
    {
        return new IdentityAuthenticationOptionsValidator()
            .Validate(Options.DefaultName, options);
    }

    private static string CreateToken(
        string issuer,
        string audience = Audience,
        SecurityKey? signingKey = null,
        DateTime? notBefore = null,
        DateTime? expires = null)
    {
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            issuer,
            audience,
            [
                new Claim(JwtRegisteredClaimNames.Sub, "user-1"),
                new Claim("unique_name", "admin-user"),
                new Claim("role", "admin")
            ],
            notBefore ?? now.AddSeconds(-1),
            expires ?? now.AddMinutes(5),
            new SigningCredentials(signingKey ?? SigningKey, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static ClaimsPrincipal ValidateToken(string token, TokenValidationParameters parameters)
    {
        return new JwtSecurityTokenHandler().ValidateToken(token, parameters, out _);
    }

    private static MessageReceivedContext CreateMessageReceivedContext(JwtBearerOptions options)
    {
        var scheme = new AuthenticationScheme(
            JwtBearerDefaults.AuthenticationScheme,
            JwtBearerDefaults.AuthenticationScheme,
            typeof(JwtBearerHandler));
        return new MessageReceivedContext(new DefaultHttpContext(), scheme, options);
    }
}
