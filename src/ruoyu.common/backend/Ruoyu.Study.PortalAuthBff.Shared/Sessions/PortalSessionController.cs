using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions;

[ApiController,AllowAnonymous,Route("api/auth/session")]
[ResponseCache(NoStore = true,Location = ResponseCacheLocation.None)]
public sealed class PortalSessionController : ControllerBase
{
    [HttpPost("logout")]
    public async Task<IActionResult> LogoutAsync()
    {
        var manager = HttpContext.RequestServices.GetService<PortalSessionManager>();
        if (manager == null) return NotFound();
        if (!manager.SameOrigin(Request) || PortalSessionManager.Session(Request)==Guid.Empty) return Forbid();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await manager.LogoutAsync(HttpContext,deadline.Token);
        return NoContent();
    }
}
