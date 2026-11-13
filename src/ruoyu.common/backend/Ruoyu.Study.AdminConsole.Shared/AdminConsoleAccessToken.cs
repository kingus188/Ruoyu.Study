using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authentication;

namespace Ruoyu.Study.AdminConsole;

/// <summary>
/// The signed-in administrator's SignaCore access token, read from the console's server-side
/// session. A console forwards it as a Bearer token when a domain service must see the
/// administrator themself (for example Mistake's administrator-only writes). The token never
/// reaches the browser; its audience is the console's own application, so the receiving
/// service must list that application in <c>IdentityService:AdminAudience</c>.
/// </summary>
public sealed class AdminConsoleAccessToken
{
    /// <summary>The access token of the current console session, or null without a live session.</summary>
    public Task<string?> GetAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.GetTokenAsync(AdminConsoleDefaults.AuthenticationScheme, "access_token");
    }
}
