using Ruoyu.Study.AdminConsole;

namespace AssistantWebApi.Services;

/// <summary>
/// Assistant Portal's administration console (ADR-0030). Assistant Web is published under
/// <c>/assistant</c>, so the page is <c>/assistant/console/</c> and every console route, sign-in
/// included, is <c>/assistant/api/console/*</c> on this API; Assistant Web's nginx forwards those
/// routes without stripping the prefix.
/// </summary>
internal static class AssistantPortalConsole
{
    public static readonly AdminConsolePortal Portal =
        new("AssistantPortal.ConsoleSession", "AssistantPortal.ConsoleCsrf", "/assistant/console/", "/assistant");
}
