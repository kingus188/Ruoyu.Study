using Microsoft.IdentityModel.Tokens;

namespace Ruoyu.Study.Common.Authentication;

public static class IdentityTokenValidationParametersFactory
{
    public static TokenValidationParameters Create(
        IdentityAuthenticationOptions options,
        IEnumerable<SecurityKey>? signingKeys = null,
        string? nameClaimType = null,
        string? roleClaimType = null,
        string? audienceOverride = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        var parameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = signingKeys,
            ValidateIssuer = true,
            ValidIssuers = options.GetValidIssuers(),
            ValidateAudience = true,
            // A non-null override replaces the configured audience with an
            // exact-match requirement; an empty override combined with
            // ValidateAudience=true rejects every token (fail closed).
            ValidAudience = audienceOverride is null
                ? options.Audience
                : audienceOverride.Trim(),
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromSeconds(options.ClockSkewSeconds)
        };

        if (!string.IsNullOrWhiteSpace(nameClaimType))
        {
            parameters.NameClaimType = nameClaimType;
        }

        if (!string.IsNullOrWhiteSpace(roleClaimType))
        {
            parameters.RoleClaimType = roleClaimType;
        }

        return parameters;
    }
}
