using System.Security.Claims;

namespace Ruoyu.Study.AdminConsole;

internal static class AdminConsoleRoleGate
{
    /// <summary>
    /// Whether the principal carries the role, under the short JWT claim name or the mapped
    /// URI. Role values match exactly; a blank required role admits nobody.
    /// </summary>
    internal static bool HasRole(ClaimsPrincipal? principal, string? role) =>
        principal is not null && !string.IsNullOrWhiteSpace(role)
        && principal.Claims.Any(claim => (claim.Type == "role" || claim.Type == ClaimTypes.Role)
            && string.Equals(claim.Value, role, StringComparison.Ordinal));
}
