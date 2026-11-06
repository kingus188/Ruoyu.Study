using Microsoft.AspNetCore.Http;
using SignaCore.Client.AspNetCore;

namespace Ruoyu.Study.AdminConsole;

/// <summary>
/// Presents the package's protocol outcomes to the console page. Browser navigations (start,
/// callback, failure page, logout return) land on the console page with a bounded
/// <c>authError</c>; the session and logout endpoints, called with <c>fetch</c>, answer the
/// Portals' JSON envelope. No body ever carries a token, code, state or query string.
/// </summary>
internal sealed class AdminConsoleResponseWriter(AdminConsolePortal portal) : ISignaCoreHostedLoginResponseWriter
{
    public Task WriteSignInUnavailableAsync(HttpContext context, CancellationToken cancellationToken)
        => RedirectAsync(context, "unavailable", cancellationToken);

    public Task WriteSignInFailureAsync(HttpContext context, SignaCoreSignInReason reason, CancellationToken cancellationToken)
        => RedirectAsync(context, AuthError(reason), cancellationToken);

    public Task WriteFailurePageAsync(HttpContext context, SignaCoreSignInReason? reason, CancellationToken cancellationToken)
        => RedirectAsync(context, reason is { } value ? AuthError(value) : "sign_in_failed", cancellationToken);

    public async Task WriteSessionStatusAsync(HttpContext context, SignaCoreSessionStatus status, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        context.Response.Headers.CacheControl = "no-store";
        // The console never reads a Bearer credential, not even to report on it.
        if (context.Request.Headers.ContainsKey("Authorization"))
        {
            await AdminConsoleResponses.WriteAsync(context.Response, StatusCodes.Status401Unauthorized, "unauthorized", cancellationToken);
            return;
        }
        // An expired session is reported only while its cookie is still present, which is the
        // signal the page uses to say "sign in again"; a browser without a cookie is anonymous.
        var hasCookie = !string.IsNullOrEmpty(context.Request.Cookies[portal.SessionCookieName]);
        await context.Response.WriteAsJsonAsync(new
        {
            success = true,
            data = new
            {
                authenticated = status.Authenticated,
                displayName = status.Authenticated ? status.DisplayName : null,
                requiresReauthentication = !status.Authenticated && hasCookie
            }
        }, cancellationToken);
    }

    public async Task WriteLogoutPreparedAsync(HttpContext context, string logoutUri, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        context.Response.Headers.CacheControl = "no-store";
        // The page navigates to the package-verified URI itself; fetch must not follow it.
        await context.Response.WriteAsJsonAsync(new { success = true, data = new { logoutUrl = logoutUri } }, cancellationToken);
    }

    public async Task WriteLogoutLocalOnlyAsync(HttpContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        context.Response.Headers.CacheControl = "no-store";
        await context.Response.WriteAsJsonAsync(new { success = true, data = new { logoutUrl = (string?)null } }, cancellationToken);
    }

    public Task WriteLogoutReturnFailedAsync(HttpContext context, CancellationToken cancellationToken)
        => RedirectAsync(context, "logout_failed", cancellationToken);

    private Task RedirectAsync(HttpContext context, string error, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Redirect(portal.Landing("authError=" + error));
        return Task.CompletedTask;
    }

    /// <summary>
    /// The closed reason vocabulary the page understands. A non-administrator is told so
    /// (<c>denied</c>), as Lexarbor does; everything without a user-facing meaning is
    /// <c>sign_in_failed</c>.
    /// </summary>
    internal static string AuthError(SignaCoreSignInReason reason) => reason switch
    {
        SignaCoreSignInReason.AuthorityUnreachable => "identity_unavailable",
        SignaCoreSignInReason.UserCanceled => "canceled",
        SignaCoreSignInReason.PreSignInDenied => "denied",
        SignaCoreSignInReason.AccessDenied => "denied",
        _ => "sign_in_failed"
    };
}
