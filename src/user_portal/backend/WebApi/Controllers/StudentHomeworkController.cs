using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.PortalAuthBff.Shared.Http;

namespace WebApi.Controllers;

/// <summary>
/// Student BFF proxy for Periodic homework student endpoints
/// (homework:5009/api/student/homework/*). All methods [Authorize];
/// JwtForwardingHandler propagates the caller's token so homework service
/// can authorize the student. Body/query forwarded verbatim (studentId in body).
/// </summary>
[ApiController]
[Authorize]
[Route("api/student/homework")]
public class StudentHomeworkController : ControllerBase
{
    private readonly HomeworkProxyService _proxy;
    private readonly ILogger<StudentHomeworkController> _logger;

    public StudentHomeworkController(HomeworkProxyService proxy, ILogger<StudentHomeworkController> logger)
    {
        _proxy = proxy;
        _logger = logger;
    }

    // GET /api/student/homework/{id}/calendar — view check-in calendar
    [HttpGet("{id:guid}/calendar")]
    public Task<IActionResult> GetCalendar(Guid id, CancellationToken ct) =>
        Proxy("GET", $"student/homework/{id}/calendar", ct);

    // POST /api/student/homework/{id}/daily-submit — daily check-in submit
    [HttpPost("{id:guid}/daily-submit")]
    public Task<IActionResult> DailySubmit(Guid id, CancellationToken ct) =>
        Proxy("POST", $"student/homework/{id}/daily-submit", ct);

    private async Task<IActionResult> Proxy(string method, string path, CancellationToken ct)
    {
        var result = await _proxy.ForwardAsync(method, path, ct);
        return result.ToActionResult();
    }
}
