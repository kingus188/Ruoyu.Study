using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

/// <summary>
/// Exchanges password, SMS-code or refresh-token credentials for an Identity access token
/// (<c>POST /api/auth/token</c>). Replaces the inline HTTP calls in
/// <c>AuthController.SmsLogin</c> and <c>AuthController.Sso</c>.
/// </summary>
public interface IIdentityTokenExchange
{
    /// <summary>
    /// Performs the explicitly selected grant. Empty or mixed credentials are rejected
    /// with <see cref="ArgumentException"/> before an HTTP request is sent.
    /// </summary>
    /// <returns>
    /// The deserialized <see cref="IdentityTokenResponse"/> on a 2xx response.
    /// On HTTP-level failure (non-success status, network error, empty body or invalid JSON) the
    /// method throws <see cref="HttpRequestException"/>; callers should catch it and
    /// surface a 502 / error response. On business failure <c>Success</c> is false.
    /// Cancellation propagates as <see cref="OperationCanceledException"/>.
    /// </returns>
    Task<IdentityTokenResponse> ExchangeAsync(IdentityTokenRequest request, CancellationToken ct = default);
}
