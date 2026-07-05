using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

/// <summary>
/// Exchanges SMS-code or refresh-token credentials for an Identity access token
/// (<c>POST /api/auth/token</c>). Replaces the inline HTTP calls in
/// <c>AuthController.SmsLogin</c> and <c>AuthController.Sso</c>.
/// </summary>
public interface IIdentityTokenExchange
{
    /// <summary>
    /// Performs the token exchange. When <paramref name="request"/>.<c>SmsCode</c>
    /// is non-empty, an SMS grant is performed; otherwise a refresh-token grant.
    /// </summary>
    /// <returns>
    /// The deserialized <see cref="IdentityTokenResponse"/> on a 2xx response.
    /// On HTTP-level failure (non-success status, network error, or empty body) the
    /// method throws <see cref="HttpRequestException"/>; callers should catch it and
    /// surface a 502 / error response. On business failure <c>Success</c> is false.
    /// </returns>
    Task<IdentityTokenResponse> ExchangeAsync(IdentityTokenRequest request, CancellationToken ct = default);
}
