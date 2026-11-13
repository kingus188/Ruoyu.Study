namespace Ruoyu.Study.AdminConsole;

/// <summary>
/// Well-known names of a Portal administration console (ADR-0030): the console API and
/// hosted-login prefixes, the authorization policy console controllers require, and the
/// authentication schemes behind it.
/// </summary>
public static class AdminConsoleDefaults
{
    /// <summary>Configuration section of the console's SignaCore application.</summary>
    public const string SectionName = "AdminConsole";

    /// <summary>Prefix of every console API route. Responses under it are never cached.</summary>
    public const string ApiPrefix = "/api/console";

    /// <summary>
    /// Prefix the hosted-login endpoints are mapped under: start, callback, session, csrf,
    /// logout and logout/return. The registered redirect URI must end in
    /// <c>/api/console/auth/callback</c>.
    /// </summary>
    public const string AuthPrefix = ApiPrefix + "/auth";

    /// <summary>The policy every console controller requires.</summary>
    public const string PolicyName = "AdminConsole";

    /// <summary>
    /// The policy scheme behind <see cref="PolicyName"/>. It authenticates only from the
    /// console session and answers challenge and forbid with JSON instead of redirecting.
    /// </summary>
    public const string AuthenticationScheme = "AdminConsole";

    /// <summary>The scheme that writes the console API's JSON 401/403 answers.</summary>
    public const string PresentationScheme = "AdminConsole.Presentation";

    internal const string SessionScheme = "AdminConsole.Session";
    internal const string OidcScheme = "AdminConsole.Oidc";
    internal const string CsrfHeader = "X-SignaCore-CSRF";

    /// <summary>The SignaCore role an administrator must hold to sign in.</summary>
    public const string DefaultRequiredRole = "admin";
}
