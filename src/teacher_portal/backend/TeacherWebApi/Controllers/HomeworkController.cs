using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.PortalAuthBff.Shared.Http;

namespace TeacherWebApi.Controllers;

/// <summary>
/// Teacher BFF proxy for Normal homework endpoints (homework:5009/api/homework/*).
/// All methods are [Authorize]; JwtForwardingHandler propagates the caller's token.
/// Body/query are forwarded verbatim — studentId is passed by frontend (target student),
/// teacherId is resolved by the homework service from JWT claims for periodic create.
/// </summary>
[ApiController]
[Authorize]
[Route("api/homework")]
public class HomeworkController : ControllerBase
{
    private readonly HomeworkProxyService _proxy;
    private readonly ILogger<HomeworkController> _logger;

    public HomeworkController(HomeworkProxyService proxy, ILogger<HomeworkController> logger)
    {
        _proxy = proxy;
        _logger = logger;
    }

    // 1. POST /api/homework — create normal homework (teacher assigns to student)
    [HttpPost]
    public Task<IActionResult> Create(CancellationToken ct) =>
        Proxy("POST", "homework", ct);

    // 2. GET /api/homework/{id} — homework detail
    [HttpGet("{id:guid}")]
    public Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        Proxy("GET", $"homework/{id}", ct);

    // 3. GET /api/homework — list (filtered by studentId/subject/status query)
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        Proxy("GET", "homework", ct);

    // 4. PUT /api/homework/{id} — update homework
    [HttpPut("{id:guid}")]
    public Task<IActionResult> Update(Guid id, CancellationToken ct) =>
        Proxy("PUT", $"homework/{id}", ct);

    // 5. DELETE /api/homework/{id} — delete homework
    [HttpDelete("{id:guid}")]
    public Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        Proxy("DELETE", $"homework/{id}", ct);

    // 7. POST /api/homework/{id}/review — teacher review normal homework
    [HttpPost("{id:guid}/review")]
    public Task<IActionResult> Review(Guid id, CancellationToken ct) =>
        Proxy("POST", $"homework/{id}/review", ct);

    // 9. GET /api/homework/{id}/process-history — process log history
    [HttpGet("{id:guid}/process-history")]
    public Task<IActionResult> GetHistory(Guid id, CancellationToken ct) =>
        Proxy("GET", $"homework/{id}/process-history", ct);

    private async Task<IActionResult> Proxy(string method, string path, CancellationToken ct)
    {
        var result = await _proxy.ForwardAsync(method, path, ct);
        return result.ToActionResult();
    }
}
