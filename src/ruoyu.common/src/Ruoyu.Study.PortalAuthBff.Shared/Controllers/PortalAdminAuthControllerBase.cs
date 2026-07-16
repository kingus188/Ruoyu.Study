using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ruoyu.Study.PortalAuthBff.Shared.Controllers;

/// <summary>
/// Base class for portal admin-facing controllers. Provides the shared
/// <see cref="ValidateAdminRequest"/> guard used by <c>AdminController</c> in teacher_portal
/// and assistant_portal. The actual behavior reads <c>Admin:ApiKey</c> from configuration and
/// compares it against the <c>X-Admin-Key</c> request header (matching the original per-portal
/// implementation byte-for-byte). P1 will extend this base with SSO/Callback endpoints.
/// </summary>
[ApiController]
public abstract class PortalAdminAuthControllerBase : ControllerBase
{
    /// <summary>
    /// Returns <c>null</c> when the request carries a valid <c>X-Admin-Key</c> header;
    /// otherwise returns <c>503</c> (when <c>Admin:ApiKey</c> is unset) or <c>401</c>.
    /// Callers should early-return when the result is non-null.
    /// </summary>
    protected IActionResult? ValidateAdminRequest()
    {
        var configuration = HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var adminApiKey = configuration["Admin:ApiKey"];
        if (string.IsNullOrWhiteSpace(adminApiKey))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        if (!HttpContext.Request.Headers.TryGetValue("X-Admin-Key", out var key) || key != adminApiKey)
        {
            return Unauthorized();
        }

        return null;
    }
}
