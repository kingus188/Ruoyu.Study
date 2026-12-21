using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.PortalAuthBff.Shared.Services;

namespace Ruoyu.Study.PortalAuthBff.Shared.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/auth/login-options")]
public sealed class LoginOptionsController(IIdentityLoginOptionsClient client) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await client.GetAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (result?.BrowserSessionSupported == true) BrowserSession.Prepare(HttpContext);
        return result is not null ? Ok(result) : StatusCode(StatusCodes.Status502BadGateway, new
        {
            success = false,
            code = "LOGIN_OPTIONS_UNAVAILABLE",
            message = "暂时无法获取登录方式，请使用账号密码登录"
        });
    }
}
