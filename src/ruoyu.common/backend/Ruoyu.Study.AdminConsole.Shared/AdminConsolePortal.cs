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
public sealed record AdminConsolePortal(string SessionCookieName, string AntiforgeryCookieName, string LandingPath)
{
    internal string Landing(string query) => LandingPath + "?" + query;
}
