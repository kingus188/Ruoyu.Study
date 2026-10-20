using System.Security.Claims;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

/// <summary>Exchanges only for the account authenticated by the calling request.</summary>
public static class PortalSwitchGrant
{
    public static async Task<IdentityTokenResponse?> ExchangeAsync(
        IIdentityTokenExchange exchange, ClaimsPrincipal principal, string refreshToken,
        string clientType, CancellationToken cancellationToken)
    {
        var accountId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? principal.FindFirst("sub")?.Value;
        if (principal.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(accountId))
            return null;
        var response = await exchange.ExchangeAsync(
            IdentityTokenRequest.ForRefreshToken(refreshToken, clientType), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (!response.Success || response.UserInfo?.UserId != accountId)
            return null;
        if (string.IsNullOrWhiteSpace(response.AccessToken) || string.IsNullOrWhiteSpace(response.RefreshToken))
            throw new HttpRequestException("Identity returned an incomplete switch response.");
        return response;
    }
}
