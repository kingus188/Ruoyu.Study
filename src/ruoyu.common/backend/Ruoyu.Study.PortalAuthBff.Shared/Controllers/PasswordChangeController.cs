using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;

namespace Ruoyu.Study.PortalAuthBff.Shared.Controllers;

[ApiController]
[Authorize]
[Route("api/auth/change-password")]
public sealed class PasswordChangeController(IIdentityPasswordChangeClient client) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> ChangeAsync([FromBody] PasswordChangeRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!string.Equals(User.FindFirst("auth_method")?.Value, "Password", StringComparison.Ordinal))
            return Result(StatusCodes.Status403Forbidden, "PASSWORD_CHANGE_NOT_ALLOWED",
                "仅账号密码登录的用户可以修改密码，请使用账号密码登录后再试");
        if (string.IsNullOrWhiteSpace(request.CurrentPassword) || string.IsNullOrWhiteSpace(request.NewPassword))
            return Result(StatusCodes.Status400BadRequest, "PASSWORD_REQUIRED", "请输入当前密码和新密码");

        var token = await HttpContext.GetTokenAsync("access_token");
        if (string.IsNullOrEmpty(token))
            return Unauthorized();
        var result = await client.ChangeAsync(request, token, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return result switch
        {
            IdentityPasswordChangeResult.Changed => Result(StatusCodes.Status200OK, "PASSWORD_CHANGED",
                "密码已修改，所有设备都需要重新登录"),
            IdentityPasswordChangeResult.CurrentPasswordIncorrect => Result(StatusCodes.Status400BadRequest,
                "CURRENT_PASSWORD_INCORRECT", "当前密码不正确，多次输错会暂时锁定账号登录"),
            IdentityPasswordChangeResult.NewPasswordWeak => Result(StatusCodes.Status400BadRequest,
                "NEW_PASSWORD_WEAK", "新密码至少 8 位，且须包含大写字母、小写字母和数字"),
            IdentityPasswordChangeResult.SessionExpired => Result(StatusCodes.Status401Unauthorized,
                "SESSION_EXPIRED", "登录已失效，请重新登录"),
            _ => Result(StatusCodes.Status502BadGateway, "PASSWORD_CHANGE_UNAVAILABLE", "暂时无法修改密码，请稍后再试")
        };
    }

    private ObjectResult Result(int status, string code, string message) =>
        StatusCode(status, new { success = status == StatusCodes.Status200OK, code, message });
}
