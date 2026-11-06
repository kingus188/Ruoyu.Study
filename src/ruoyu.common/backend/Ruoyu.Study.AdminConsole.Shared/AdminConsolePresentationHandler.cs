using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ruoyu.Study.AdminConsole;

/// <summary>
/// Writes the console API's JSON 401/403 answers in place of the session scheme's
/// redirect-to-sign-in. It never authenticates anyone.
/// </summary>
internal sealed class AdminConsolePresentationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(AuthenticateResult.NoResult());

    protected override Task HandleChallengeAsync(AuthenticationProperties properties) =>
        AdminConsoleResponses.WriteAsync(Response, StatusCodes.Status401Unauthorized, "unauthorized", Context.RequestAborted);

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties) =>
        AdminConsoleResponses.WriteAsync(Response, StatusCodes.Status403Forbidden, "forbidden", Context.RequestAborted);
}
