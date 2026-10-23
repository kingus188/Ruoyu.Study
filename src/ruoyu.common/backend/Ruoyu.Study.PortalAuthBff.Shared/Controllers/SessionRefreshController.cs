using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;

namespace Ruoyu.Study.PortalAuthBff.Shared.Controllers;

/// <summary>
/// Renews this Portal's browser session with its own refresh token (ADR-0020). The access
/// token may already be expired, so the refresh token is the only credential; SignaCore
/// rotates it and binds it to the configured application. No account, student, role or
/// subject projection happens here: every later request is authorized as before.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/auth/refresh")]
public sealed class SessionRefreshController(
    IIdentityTokenExchange exchange, ILogger<SessionRefreshController> logger) : ControllerBase
{
    [HttpPost]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> RefreshAsync([FromBody] SessionRefreshRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Request.Headers["Sec-Fetch-Site"] == "cross-site")
            return Failure(StatusCodes.Status403Forbidden, "SESSION_REFRESH_FORBIDDEN", "请在本站页面中继续操作");
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return Failure(StatusCodes.Status400BadRequest, "REFRESH_TOKEN_REQUIRED", "登录已过期，请重新登录");
        try
        {
            // ClientType never reaches SignaCore; the configured application identifies this Portal.
            var response = await exchange.ExchangeAsync(
                IdentityTokenRequest.ForRefreshToken(request.RefreshToken, string.Empty), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (!response.Success)
                return Failure(StatusCodes.Status401Unauthorized, "SESSION_EXPIRED", "登录已过期，请重新登录");
            if (string.IsNullOrWhiteSpace(response.AccessToken) || string.IsNullOrWhiteSpace(response.RefreshToken))
            {
                logger.LogError("Identity returned an incomplete session refresh response.");
                return Unavailable();
            }
            return Ok(new
            {
                success = true,
                accessToken = response.AccessToken,
                refreshToken = response.RefreshToken,
                expiresIn = response.ExpiresIn,
                expiresAt = response.ExpiresAt
            });
        }
        catch (HttpRequestException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            logger.LogError("Identity session refresh request failed.");
            return Unavailable();
        }
    }

    private ObjectResult Unavailable() =>
        Failure(StatusCodes.Status502BadGateway, "SESSION_REFRESH_UNAVAILABLE", "暂时无法续期登录，请稍后重试");

    private ObjectResult Failure(int status, string code, string message) =>
        StatusCode(status, new { success = false, code, message });
}
