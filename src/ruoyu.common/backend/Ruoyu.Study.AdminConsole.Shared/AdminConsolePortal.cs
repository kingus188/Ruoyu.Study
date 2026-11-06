namespace Ruoyu.Study.AdminConsole;

/// <summary>
/// What distinguishes one Portal's console from another's. Portals can share a browser
/// origin (Teacher and Assistant Portal sit under User Web's origin), so each console needs
/// its own cookie names.
/// </summary>
/// <param name="SessionCookieName">The opaque console session cookie.</param>
/// <param name="AntiforgeryCookieName">The console's antiforgery cookie.</param>
/// <param name="LandingPath">
/// The console page's local path, for example <c>/console/</c>. Sign-in failures and the
/// logout return land here.
/// </param>
/// <param name="PathBase">
/// The public path prefix the Portal is served under, for example <c>/teacher</c>, or empty.
/// The console API then lives at <c>{PathBase}/api/console</c> on the Portal API itself: the
/// package requires the mapped callback path to equal the registered redirect URI's path, so
/// the reverse proxy forwards console routes without stripping the prefix.
/// </param>
public sealed record AdminConsolePortal(string SessionCookieName, string AntiforgeryCookieName, string LandingPath, string PathBase = "")
{
    /// <summary>Prefix of every console API route of this Portal.</summary>
    public string ApiPrefix => PathBase + AdminConsoleDefaults.ApiPrefix;

    /// <summary>Prefix of this Portal's hosted-login endpoints.</summary>
    public string AuthPrefix => PathBase + AdminConsoleDefaults.AuthPrefix;

    internal string Landing(string query) => LandingPath + "?" + query;
}
