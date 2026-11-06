using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ruoyu.Study.Common.Authentication;

/// <summary>
/// Well-known scheme and policy names for the controlled Admin AppId audience
/// compatibility window on Teacher/Assistant management endpoints.
/// </summary>
public static class RuoyuAdminApiAuthorization
{
    /// <summary>JWT Bearer scheme that validates the exact configured Admin AppId audience.</summary>
    public const string SchemeName = "RuoyuAdminAudience";

    /// <summary>Policy accepting the shared audience scheme or the Admin AppId audience scheme with role=admin.</summary>
    public const string PolicyName = "RuoyuAdminApi";
}

public static class RuoyuAdminAudienceJwtBearerExtensions
{
    /// <summary>
    /// Registers a second JWT Bearer scheme that accepts only the explicitly
    /// configured Admin AppId audience (<c>IdentityService:AdminAudience</c>, or
    /// the deploy-test environment variable <c>IDENTITY_APP_ID_ADMIN</c>), plus
    /// the <see cref="RuoyuAdminApiAuthorization.PolicyName"/> authorization
    /// policy that accepts either that scheme or the default shared-audience
    /// scheme, always still requiring <c>role=admin</c> and the existing
    /// issuer/signing-key/lifetime validation.
    ///
    /// The policy is intentionally the only consumer of the new scheme: plain
    /// <c>[Authorize]</c> endpoints keep authenticating through the default
    /// scheme and keep rejecting Admin AppId audience tokens.
    ///
    /// When no Admin audience is configured the scheme still exists but accepts
    /// no audience at all (fail closed); the shared audience path is unaffected.
    ///
    /// When <c>IdentityService:AdminApiStrictAudience</c> is true the policy is
    /// tightened to register only the Admin AppId audience scheme, so shared
    /// audience tokens are rejected on the management endpoints while plain
    /// <c>[Authorize]</c> endpoints stay unchanged. Strict mode without a
    /// configured Admin audience fails startup validation because no usable
    /// management path would remain.
    /// </summary>
    public static IServiceCollection AddRuoyuAdminAudienceJwtBearer(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<RuoyuJwtBearerConsumerOptions>? configureConsumer = null)
    {
        if (services is null) throw new ArgumentNullException(nameof(services));
        if (configuration is null) throw new ArgumentNullException(nameof(configuration));

        var identityOptions = configuration
            .GetSection(IdentityAuthenticationOptions.SectionName)
            .Get<IdentityAuthenticationOptions>() ?? new IdentityAuthenticationOptions();
        identityOptions.AdminAudience ??= configuration["IDENTITY_APP_ID_ADMIN"];
        var validation = new IdentityAuthenticationOptionsValidator()
            .Validate(Options.DefaultName, identityOptions);
        if (validation.Failed)
        {
            throw new OptionsValidationException(
                IdentityAuthenticationOptions.SectionName,
                typeof(IdentityAuthenticationOptions),
                validation.Failures);
        }

        var consumerOptions = new RuoyuJwtBearerConsumerOptions();
        configureConsumer?.Invoke(consumerOptions);

        // Exact match only: wildcards, self-reported headers and role-only
        // bypasses are not accepted anywhere on this path.
        var adminAudience = identityOptions.GetAdminAudience();

        // Strict mode without a usable admin audience leaves no viable
        // management path at all (the shared scheme is dropped and the admin
        // scheme rejects everything), which can only be a configuration
        // error: fail startup instead of serving a silent all-401 surface.
        // The message deliberately references configuration keys only.
        if (identityOptions.AdminApiStrictAudience && adminAudience is null)
        {
            throw new OptionsValidationException(
                IdentityAuthenticationOptions.SectionName,
                typeof(IdentityAuthenticationOptions),
                new[]
                {
                    "IdentityService:AdminApiStrictAudience=true requires IdentityService:AdminAudience to be configured.",
                });
        }

        services.AddAuthentication()
            .AddJwtBearer(RuoyuAdminApiAuthorization.SchemeName, options =>
            {
                options.Authority = identityOptions.Authority.Trim().TrimEnd('/');
                options.RequireHttpsMetadata = identityOptions.RequireHttpsMetadata;
                options.MapInboundClaims = consumerOptions.MapInboundClaims;
                var adminAudiences = identityOptions.GetAdminAudiences();
                options.TokenValidationParameters = IdentityTokenValidationParametersFactory.Create(
                    identityOptions,
                    nameClaimType: consumerOptions.NameClaimType,
                    roleClaimType: consumerOptions.RoleClaimType,
                    // Null AdminAudience means unconfigured: reject every token.
                    audienceOverride: adminAudiences.Count == 0 ? string.Empty : adminAudiences[0]);
                if (adminAudiences.Count > 1)
                {
                    // Several exact application ids (ADMIN and the Portal consoles, ADR-0030).
                    options.TokenValidationParameters.ValidAudience = null;
                    options.TokenValidationParameters.ValidAudiences = adminAudiences;
                }
            });

        services.AddAuthorization(options => options.AddPolicy(
            RuoyuAdminApiAuthorization.PolicyName,
            policy =>
            {
                if (identityOptions.AdminApiStrictAudience)
                {
                    // Tightened window: management endpoints authenticate only
                    // through the exact Admin AppId audience scheme; the shared
                    // audience scheme is no longer consulted.
                    policy.AddAuthenticationSchemes(RuoyuAdminApiAuthorization.SchemeName);
                }
                else
                {
                    policy.AddAuthenticationSchemes(
                        JwtBearerDefaults.AuthenticationScheme,
                        RuoyuAdminApiAuthorization.SchemeName);
                }

                policy.RequireRole("admin");
            }));

        return services;
    }
}
