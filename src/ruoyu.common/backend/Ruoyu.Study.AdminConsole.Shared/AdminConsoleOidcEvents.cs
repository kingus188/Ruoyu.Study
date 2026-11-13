using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Ruoyu.Study.AdminConsole;

internal sealed class AdminConsoleOidcEvents(
    AdminConsoleOidcConfiguration configuration,
    AdminConsolePortal portal,
    AdminConsoleNetworkGate networks,
    AdminConsoleLogoutStore logouts,
    IOptionsMonitor<AdminConsoleOptions> settings,
    TimeProvider clock) : OpenIdConnectEvents
{
    private const string FailureKey = "AdminConsole.SignInFailure";
    internal const string LogoutKey = "AdminConsole.Logout";
    private static readonly JsonWebTokenHandler AccessTokenHandler = new();

    public override Task RedirectToIdentityProvider(RedirectContext context)
    {
        if (!configuration.IsAuthorityEndpoint(context.ProtocolMessage.IssuerAddress))
            throw new HttpRequestException("The OIDC authorization endpoint is outside the configured authority.");

        // nginx can forward the request under an internal host; use the exact registered URI.
        context.ProtocolMessage.RedirectUri = configuration.RedirectUri.AbsoluteUri;
        return Task.CompletedTask;
    }

    public override async Task MessageReceived(MessageReceivedContext context)
    {
        if (!await AdminConsoleAuthEndpoints.EnforceAsync(context.HttpContext, networks))
        {
            context.HandleResponse();
            return;
        }

        var query = context.Request.Query;
        if (!HttpMethods.IsGet(context.Request.Method)
            || context.Request.Headers.ContainsKey("Authorization")
            || query["state"].Count != 1 || query["iss"].Count != 1
            || !string.Equals(query["iss"][0], configuration.Issuer, StringComparison.Ordinal)
            || query["code"].Count + query["error"].Count != 1)
            context.Fail("Invalid OIDC authorization response.");
    }

    public override async Task TokenValidated(TokenValidatedContext context)
    {
        var response = context.TokenEndpointResponse;
        var now = clock.GetUtcNow();
        if (context.SecurityToken is not JwtSecurityToken { RawSignature.Length: > 0 } identity
            || identity.Issuer != configuration.Issuer || string.IsNullOrEmpty(identity.Subject)
            || identity.IssuedAt == DateTime.MinValue || identity.IssuedAt > now.UtcDateTime
            || response is null || string.IsNullOrEmpty(response.AccessToken)
            || (!string.IsNullOrEmpty(response.Scope)
                && response.Scope.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Any(scope => !context.Options.Scope.Contains(scope)))
            || !string.Equals(response.TokenType, "Bearer", StringComparison.OrdinalIgnoreCase)
            || !int.TryParse(response.ExpiresIn, NumberStyles.None, CultureInfo.InvariantCulture, out var expiresIn)
            || expiresIn <= 0)
        {
            context.Fail("Invalid OIDC token response.");
            return;
        }

        var metadata = await context.Options.ConfigurationManager!.GetConfigurationAsync(context.HttpContext.RequestAborted);
        // The access token is the existing role authority and may be forwarded to domain services.
        var parameters = context.Options.TokenValidationParameters.Clone();
        parameters.ValidIssuer = configuration.Issuer;
        parameters.IssuerSigningKeys = metadata.SigningKeys;
        parameters.ValidTypes = ["at+jwt"];
        var access = await AccessTokenHandler.ValidateTokenAsync(response.AccessToken, parameters);
        if (!access.IsValid || access.SecurityToken is not JsonWebToken token
            || token.Subject != identity.Subject || token.IssuedAt == DateTime.MinValue || token.IssuedAt > now.UtcDateTime
            || token.ValidTo <= now.UtcDateTime)
        {
            context.Fail("Invalid OIDC access token.");
            return;
        }

        if (!AdminConsoleRoleGate.HasRole(new(access.ClaimsIdentity), settings.CurrentValue.RequiredRole))
        {
            context.HttpContext.Items[FailureKey] = "denied";
            context.Fail("The console role is required.");
            return;
        }

        var expires = now.AddSeconds(expiresIn);
        var accessExpiry = new DateTimeOffset(token.ValidTo, TimeSpan.Zero);
        context.Properties!.ExpiresUtc = accessExpiry < expires ? accessExpiry : expires;
        context.Properties.IsPersistent = true;
        // The middleware still validates the OIDC token response and nonce before signing in.
    }

    public override async Task RemoteFailure(RemoteFailureContext context)
    {
        context.HandleResponse();
        if (!await AdminConsoleAuthEndpoints.EnforceAsync(context.HttpContext, networks))
            return;

        var error = context.HttpContext.Items[FailureKey] as string ?? (context.Failure switch
        {
            HttpRequestException or TimeoutException => "identity_unavailable",
            _ when context.Failure?.InnerException is HttpRequestException => "identity_unavailable",
            _ => "sign_in_failed"
        });
        AdminConsoleAuthEndpoints.RedirectError(context.HttpContext, portal, error);
    }

    public override async Task AccessDenied(AccessDeniedContext context)
    {
        context.HandleResponse();
        if (await AdminConsoleAuthEndpoints.EnforceAsync(context.HttpContext, networks))
            AdminConsoleAuthEndpoints.RedirectError(context.HttpContext, portal, "canceled");
    }

    public override Task RedirectToIdentityProviderForSignOut(RedirectContext context)
    {
        if (!configuration.IsAuthorityEndpoint(context.ProtocolMessage.IssuerAddress)
            || string.IsNullOrEmpty(context.ProtocolMessage.IdTokenHint))
            context.HandleResponse();
        else
            context.ProtocolMessage.PostLogoutRedirectUri = configuration.PostLogoutRedirectUri?.AbsoluteUri;

        return Task.CompletedTask;
    }

    public override async Task SignedOutCallbackRedirect(RemoteSignOutContext context)
    {
        context.HandleResponse();
        if (!await AdminConsoleAuthEndpoints.EnforceAsync(context.HttpContext, networks))
            return;

        var request = context.Request;
        var key = request.Cookies[AdminConsoleAuthEndpoints.LogoutCookieName(portal)];
        if (!HttpMethods.IsGet(request.Method)
            || configuration.PostLogoutRedirectUri is null || request.Query["state"].Count != 1
            || string.IsNullOrEmpty(key) || context.Properties is null || !context.Properties.Items.TryGetValue(LogoutKey, out var expected) || expected != key
            || !logouts.Complete(key))
        {
            AdminConsoleAuthEndpoints.RedirectError(context.HttpContext, portal, "logout_failed");
            return;
        }

        context.Response.Cookies.Delete(AdminConsoleAuthEndpoints.LogoutCookieName(portal),
            AdminConsoleAuthEndpoints.LogoutCookieOptions(portal, configuration));
        context.Response.Redirect(portal.LandingPath);
    }
}
