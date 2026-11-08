namespace Ruoyu.Study.AdminConsole;

/// <summary>
/// The console's client networks and own SignaCore application (a Confidential code-flow client with a
/// per-application audience), bound from the <c>AdminConsole</c> section. Every value may be
/// left blank: the Portal then starts and the console answers that sign-in is unavailable.
/// </summary>
public sealed class AdminConsoleOptions
{
    /// <summary>
    /// Client IPv4/IPv6 CIDR networks allowed to reach the console. Empty or invalid
    /// configuration disables console access; proxy-hop trust does not grant access.
    /// </summary>
    public string[] AllowedNetworks { get; set; } = [];

    /// <summary>SignaCore base address; falls back to <c>IdentityService:Authority</c>.</summary>
    public string? Authority { get; set; }

    /// <summary>The console application's AppId.</summary>
    public string? ClientId { get; set; }

    /// <summary>The console application's AppSecret; never reaches the browser.</summary>
    public string? ClientSecret { get; set; }

    /// <summary>The exact registered callback URI, ending in <c>/api/console/auth/callback</c>.</summary>
    public string? RedirectUri { get; set; }

    /// <summary>The registered post-logout URI, ending in <c>/api/console/auth/logout/return</c>.</summary>
    public string? PostLogoutRedirectUri { get; set; }

    /// <summary>The SignaCore role an administrator must hold. Defaults to <c>admin</c>.</summary>
    public string RequiredRole { get; set; } = AdminConsoleDefaults.DefaultRequiredRole;
}
