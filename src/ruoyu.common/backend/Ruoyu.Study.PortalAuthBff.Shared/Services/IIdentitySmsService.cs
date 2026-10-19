using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

/// <summary>
/// Sends an SMS verification code via the Identity service
/// (<c>POST /api/auth/sms-code</c>) on behalf of a portal BFF.
/// Replaces the per-portal inline HTTP calls in <c>AuthController.SendSmsCode</c>.
/// </summary>
public interface IIdentitySmsService
{
    /// <param name="phone">The 11-digit phone number to send the code to.</param>
    /// <param name="clientType">
    /// Caller portal identifier ("user"/"teacher"/"assistant") forwarded to Identity.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see cref="IdentitySmsResult"/> with <c>Success</c> on success; on operational or business failure
    /// <c>Success</c> is false and <c>ErrorMessage</c> describes the cause. The method
    /// never throws for HTTP/Identity failures; incoming cancellation propagates.
    /// Only the allowlisted disabled policy populates Reason.
    /// </returns>
    Task<IdentitySmsResult> SendAsync(string phone, string clientType, CancellationToken ct = default);
}
