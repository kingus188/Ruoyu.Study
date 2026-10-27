using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Learning;
namespace Ruoyu.Study.PortalAuthBff.Shared.Controllers;

/// <summary>Authoritative dates for browser calendars; independent of device clock and timezone.</summary>
[ApiController, Authorize, Route("api/learning/clock")]
public sealed class LearningClockController : ControllerBase
{
    [HttpGet]
    public IActionResult Get()
    {
        var now = (HttpContext.RequestServices.GetService(typeof(TimeProvider)) as TimeProvider ?? TimeProvider.System).GetUtcNow().ToUniversalTime();
        Response.Headers.CacheControl = "no-store";
        return Ok(new { success = true, data = new { now, today = LearningDay.From(now), offsetMinutes = LearningDay.OffsetMinutes } });
    }
}
