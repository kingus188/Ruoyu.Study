using System.Security.Claims;
using Microsoft.Extensions.Options;
using SignaCore.Client.AspNetCore;

namespace Ruoyu.Study.AdminConsole;

/// <summary>
/// The pre-sign-in gate: the package calls it after strictly validating and correlating the
/// ID token and the access token, and before any session ticket or cookie is written. Only a
/// subject whose access token carries the required SignaCore role gets a console session.
/// A session cannot outlive that access token, so a role removed in SignaCore takes effect at
/// the next sign-in at the latest.
/// </summary>
internal sealed class AdminConsoleRoleGate(IOptionsMonitor<AdminConsoleOptions> options)
    : ISignaCorePreSignInAuthorizationDecision
{
    public ValueTask<SignaCoreAuthorizationDecisionResult> DecideAsync(
        SignaCorePreSignInAuthorizationContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(HasRole(context.AccessTokenPrincipal, options.CurrentValue.RequiredRole)
            ? SignaCoreAuthorizationDecisionResult.Allowed
            : SignaCoreAuthorizationDecisionResult.Denied);
    }

    /// <summary>
    /// Whether the principal carries the role, under the short JWT claim name or the mapped
    /// URI. Role values match exactly; a blank required role admits nobody.
    /// </summary>
    internal static bool HasRole(ClaimsPrincipal? principal, string? role) =>
        principal is not null && !string.IsNullOrWhiteSpace(role)
        && principal.Claims.Any(claim => (claim.Type == "role" || claim.Type == ClaimTypes.Role)
            && string.Equals(claim.Value, role, StringComparison.Ordinal));
}
