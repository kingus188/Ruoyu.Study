using Ruoyu.Study.AdminConsole;

namespace TeacherWebApi.Services;

/// <summary>
/// Teacher Portal's administration console (ADR-0030). Teacher Web is published under
/// <c>/teacher</c>, so the page is <c>/teacher/console/</c> and every console route, sign-in
/// included, is <c>/teacher/api/console/*</c> on this API; Teacher Web's nginx forwards those
/// routes without stripping the prefix.
/// </summary>
internal static class TeacherPortalConsole
{
    public static readonly AdminConsolePortal Portal =
        new("TeacherPortal.ConsoleSession", "TeacherPortal.ConsoleCsrf", "/teacher/console/", "/teacher");
}
