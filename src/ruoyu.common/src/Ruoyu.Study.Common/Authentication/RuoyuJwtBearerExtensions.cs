using System;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Ruoyu.Study.Common.Authentication;

/// <summary>
/// Shared JWT Bearer configuration for all microservices that trust tokens issued by
/// QuantumZhou.Identity. Centralizes issuer/audience/lifetime validation so each
/// service does not duplicate the same AddAuthentication / AddJwtBearer block.
/// </summary>
public static class RuoyuJwtBearerExtensions
{
    /// <summary>
    /// Default issuer used by QuantumZhou.Identity when signing JWTs.
    /// </summary>
    public const string DefaultIssuer = "QuantumZhou.Identity";

    /// <summary>
    /// Default audience expected by all microservices.
    /// </summary>
    public const string DefaultAudience = "QuantumZhou.microservices";

    /// <summary>
    /// Registers JWT Bearer authentication and authorization using the standard
    /// Ruoyu.Study configuration keys (IdentityService:Authority, etc.).
    /// The signing key is resolved automatically via OIDC discovery (JWKS).
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">Application configuration containing the IdentityService section.</param>
    /// <param name="configureAuthorization">Optional callback to add authorization policies.</param>
    public static IServiceCollection AddRuoyuJwtBearer(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<AuthorizationOptions>? configureAuthorization = null)
    {
        if (services is null) throw new ArgumentNullException(nameof(services));
        if (configuration is null) throw new ArgumentNullException(nameof(configuration));

        var authority = configuration["IdentityService:Authority"];
        if (string.IsNullOrWhiteSpace(authority))
        {
            throw new InvalidOperationException(
                "IdentityService:Authority is required for JWT validation. " +
                "Set it via configuration or the IdentityService__Authority environment variable.");
        }

        var audience = configuration["IdentityService:Audience"] ?? DefaultAudience;
        var requireHttpsMetadata = configuration.GetValue("IdentityService:RequireHttpsMetadata", false);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = authority;
                options.Audience = audience;
                options.RequireHttpsMetadata = requireHttpsMetadata;

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = DefaultIssuer,
                    ValidateAudience = true,
                    ValidAudience = audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });

        services.AddAuthorization(options =>
        {
            // Default fallback policy: any authenticated user.
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();

            configureAuthorization?.Invoke(options);
        });

        return services;
    }
}
