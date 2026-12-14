using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Ruoyu.Study.AdminConsole;

internal static class AdminConsoleAuthEndpoints
{
    private const string AuthorizationHeader = "Authorization";
    private const string UnauthorizedError = "unauthorized";
    private const string SignInFailedError = "sign_in_failed";
    private const string LogoutFailedError = "logout_failed";
    private const int LogoutKeyBytes = 32;

    internal static void Map(RouteGroupBuilder routes)
    {
        routes.MapGet("/start", StartAsync);
        // The OIDC handler normally intercepts these paths before endpoint routing.
        routes.MapGet("/callback", (HttpContext context, AdminConsolePortal portal) => RedirectError(context, portal, SignInFailedError));
        routes.MapGet("/logout/return", (HttpContext context, AdminConsolePortal portal) => RedirectError(context, portal, LogoutFailedError));
        routes.MapGet("/signin-failed", (HttpContext context, AdminConsolePortal portal) => RedirectError(context, portal, SignInFailedError));
        routes.MapGet("/session", SessionAsync);
        routes.MapGet("/csrf", (HttpContext context, IAntiforgery antiforgery) =>
            Results.Json(new { token = WithAnonymousUser(context, () => antiforgery.GetAndStoreTokens(context)).RequestToken }));
        routes.MapPost("/logout", LogoutAsync);
        routes.MapGet("/logout/continue", ContinueLogout);
    }

    private static async Task StartAsync(HttpContext context, AdminConsolePortal portal)
    {
        if (context.RequestServices.GetService<AdminConsoleOidcConfiguration>() is null)
        {
            RedirectError(context, portal, "unavailable");
            return;
        }

        var returns = context.Request.Query["returnUrl"];
        var target = returns.Count == 0 ? "/" : returns.ToString();
        if (returns.Count > 1 || (returns.Count == 1 && target != portal.LandingPath))
        {
            RedirectError(context, portal, SignInFailedError);
            return;
        }

        try
        {
            await context.ChallengeAsync(AdminConsoleDefaults.OidcScheme, new AuthenticationProperties { RedirectUri = target });
        }
        catch (Exception exception) when (OidcUnavailable(exception) && !context.RequestAborted.IsCancellationRequested)
        {
            RedirectError(context, portal, "identity_unavailable");
        }
    }

    private static async Task SessionAsync(HttpContext context, AdminConsolePortal portal)
    {
        if (context.Request.Headers.ContainsKey(AuthorizationHeader))
        {
            await AdminConsoleResponses.WriteAsync(context.Response, StatusCodes.Status401Unauthorized, UnauthorizedError, context.RequestAborted);
            return;
        }

        var result = await context.AuthenticateAsync(AdminConsoleDefaults.SessionScheme);
        await context.Response.WriteAsJsonAsync(new
        {
            success = true,
            data = new
            {
                authenticated = result.Succeeded,
                displayName = result.Principal?.FindFirst("name")?.Value,
                requiresReauthentication = !result.Succeeded && !string.IsNullOrEmpty(context.Request.Cookies[portal.SessionCookieName])
            }
        }, context.RequestAborted);
    }

    private static async Task<IResult> LogoutAsync(
        HttpContext context, AdminConsolePortal portal, IAntiforgery antiforgery, AdminConsoleLogoutStore logouts)
    {
        if (context.Request.Headers.ContainsKey(AuthorizationHeader))
        {
            await AdminConsoleResponses.WriteAsync(context.Response, StatusCodes.Status401Unauthorized, UnauthorizedError, context.RequestAborted);
            return Results.Empty;
        }

        if (!await ValidateCsrfAsync(context, antiforgery))
            return Results.Json(new { outcome = "csrf_rejected" }, statusCode: StatusCodes.Status400BadRequest);

        var result = await context.AuthenticateAsync(AdminConsoleDefaults.SessionScheme);
        await context.SignOutAsync(AdminConsoleDefaults.SessionScheme);

        string? logoutUrl = null;
        if (AdminConsoleTicketStore.WasRevoked(context) && result.Properties?.GetTokenValue("id_token") is { Length: > 0 }
            && context.RequestServices.GetService<AdminConsoleOidcConfiguration>() is { } configuration)
        {
            var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(LogoutKeyBytes));
            var properties = new AuthenticationProperties { RedirectUri = portal.LandingPath };
            properties.Items[AdminConsoleOidcEvents.LogoutKey] = key;
            string? redirect = null;
            try
            {
                await context.SignOutAsync(AdminConsoleDefaults.OidcScheme, properties);
                redirect = context.Response.Headers.Location.ToString();
            }
            catch (Exception exception) when (OidcUnavailable(exception) && !context.RequestAborted.IsCancellationRequested)
            {
                // The local ticket is already revoked. An unavailable provider cannot restore it.
            }

            context.Response.Headers.Remove("Location");
            context.Response.StatusCode = StatusCodes.Status200OK;
            if (!string.IsNullOrEmpty(redirect) && logouts.TryAdd(key, redirect))
            {
                var cookie = LogoutCookieOptions(portal, configuration);
                cookie.MaxAge = AdminConsoleLogoutStore.Lifetime;
                context.Response.Cookies.Append(LogoutCookieName(portal), key, cookie);
                logoutUrl = portal.AuthPrefix + "/logout/continue";
            }
        }

        return Results.Json(new { success = true, data = new { logoutUrl } });
    }

    private static IResult ContinueLogout(HttpContext context, AdminConsolePortal portal, AdminConsoleLogoutStore logouts)
    {
        var key = context.Request.Cookies[LogoutCookieName(portal)];
        var redirect = string.IsNullOrEmpty(key) ? null : logouts.TakeRedirect(key);
        if (redirect is null)
        {
            RedirectError(context, portal, LogoutFailedError);
            return Results.Empty;
        }

        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        return Results.Redirect(redirect);
    }

    internal static string LogoutCookieName(AdminConsolePortal portal) => portal.SessionCookieName + ".Logout";

    internal static CookieOptions LogoutCookieOptions(AdminConsolePortal portal, AdminConsoleOidcConfiguration configuration) =>
        new()
        {
            Path = portal.AuthPrefix + "/logout",
            Secure = configuration.RedirectUri.Scheme == "https",
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax
        };

    internal static async Task<bool> ValidateCsrfAsync(HttpContext context, IAntiforgery antiforgery)
    {
        try
        {
            await WithAnonymousUser(context, () => antiforgery.ValidateRequestAsync(context));
            return true;
        }
        catch (AntiforgeryValidationException)
        {
            return false;
        }
    }

    private static T WithAnonymousUser<T>(HttpContext context, Func<T> action)
    {
        var original = context.User;
        context.User = new ClaimsPrincipal(new ClaimsIdentity());
        try { return action(); }
        finally { context.User = original; }
    }

    internal static Task<bool> EnforceAsync(HttpContext context, AdminConsoleNetworkGate networks)
    {
        context.Response.Headers.CacheControl = "no-store";
        return networks.EnforceAsync(context);
    }

    internal static void RedirectError(HttpContext context, AdminConsolePortal portal, string error) =>
        context.Response.Redirect(portal.Landing("authError=" + error));

    private static bool OidcUnavailable(Exception exception) =>
        exception is HttpRequestException or InvalidOperationException or OperationCanceledException;
}
