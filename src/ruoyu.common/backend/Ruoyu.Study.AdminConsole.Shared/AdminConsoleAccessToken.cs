using Microsoft.AspNetCore.Http;
using SignaCore.Client.AspNetCore;

namespace Ruoyu.Study.AdminConsole;

/// <summary>
/// The signed-in administrator's SignaCore access token, read from the console's server-side
/// session. A console forwards it as a Bearer token when a domain service must see the
/// administrator themself (for example Mistake's administrator-only writes). The token never
/// reaches the browser; its audience is the console's own application, so the receiving
/// service must list that application in <c>IdentityService:AdminAudience</c>.
/// </summary>
public sealed class AdminConsoleAccessToken(ITicketStore tickets, AdminConsolePortal portal, TimeProvider clock)
{
    /// <summary>The access token of the current console session, or null without a live session.</summary>
    public async Task<string?> GetAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!context.Request.Cookies.TryGetValue(portal.SessionCookieName, out var key) || string.IsNullOrEmpty(key))
            return null;

        var ticket = await tickets.RetrieveAsync(key, context.RequestAborted);
        if (ticket is null || ticket.ExpiresUtc <= clock.GetUtcNow() || string.IsNullOrEmpty(ticket.AccessToken))
            return null;
        return ticket.AccessToken;
    }
}
