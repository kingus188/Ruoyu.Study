using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.PortalAuthBff.Shared.Http;

namespace TeacherWebApi.Controllers;

/// <summary>
/// Teacher BFF proxy for Periodic homework admin endpoints
/// (homework:5009/api/admin/homework/*). All methods [Authorize];
/// JwtForwardingHandler propagates the caller's token so homework service
/// can resolve teacherId from JWT claims.
/// </summary>
[ApiController]
[Authorize]
[Route("api/admin/homework")]
public class AdminHomeworkController : ControllerBase
{
    private readonly HomeworkProxyService _proxy;
    private readonly ILogger<AdminHomeworkController> _logger;

    public AdminHomeworkController(HomeworkProxyService proxy, ILogger<AdminHomeworkController> logger)
    {
        _proxy = proxy;
        _logger = logger;
    }

    // POST /api/admin/homework/periodic — create periodic check-in task
    [HttpPost("periodic")]
    public Task<IActionResult> CreatePeriodic(CancellationToken ct) =>
        Proxy("POST", "admin/homework/periodic", ct);

    // GET /api/admin/homework/{id}/students-progress — view all students' progress
    [HttpGet("{id:guid}/students-progress")]
    public Task<IActionResult> GetStudentsProgress(Guid id, CancellationToken ct) =>
        Proxy("GET", $"admin/homework/{id}/students-progress", ct);

    // POST /api/admin/homework/{id}/review/{studentId} — teacher reviews periodic submission
    [HttpPost("{id:guid}/review/{studentId:guid}")]
    public Task<IActionResult> ReviewPeriodic(Guid id, Guid studentId, CancellationToken ct) =>
        Proxy("POST", $"admin/homework/{id}/review/{studentId}", ct);

    private async Task<IActionResult> Proxy(string method, string path, CancellationToken ct)
    {
        var result = await _proxy.ForwardAsync(method, path, ct);
        return result.ToActionResult();
    }
}
