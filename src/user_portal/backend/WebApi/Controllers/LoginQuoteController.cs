using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Services;

namespace WebApi.Controllers;

/// <summary>
/// The motivational line on the student sign-in page: one enabled line from Student's rotation
/// pool, picked at random on every request. Anonymous, because the page shows it before sign-in;
/// it answers null (the page keeps its default line) when the pool is empty or Student is down.
/// </summary>
[ApiController]
[Route("api/auth/login-quote")]
[AllowAnonymous]
public sealed class LoginQuoteController(ConsoleStudentClient students, ILogger<LoginQuoteController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            return Ok(new { success = true, data = new { text = await students.RandomLoginQuoteAsync(ct) } });
        }
        catch (ConsoleUpstreamException ex)
        {
            // Debug only: this anonymous route runs on every sign-in page view.
            logger.LogDebug("Login quote unavailable: {Status}", ex.StatusCode?.ToString() ?? "unreachable");
            return Ok(new { success = true, data = new { text = (string?)null } });
        }
    }
}
