using Ruoyu.Study.AdminConsole;

namespace WebApi.Services;

/// <summary>User Portal's administration console identity (ADR-0030).</summary>
public static class UserPortalConsole
{
    /// <summary>
    /// Cookie names are User Portal's own: Teacher and Assistant Portal consoles can share this
    /// browser origin. The page is served by User Web at <c>/console/</c>.
    /// </summary>
    public static readonly AdminConsolePortal Portal = new("UserPortal.ConsoleSession", "UserPortal.ConsoleCsrf", "/console/");
}
