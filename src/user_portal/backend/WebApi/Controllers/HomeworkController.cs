using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.PortalAuthBff.Shared.Http;

namespace WebApi.Controllers;

/// <summary>
/// Student BFF proxy for Normal homework endpoints (homework:5009/api/homework/*).
/// All methods [Authorize]; JwtForwardingHandler propagates the caller's token.
/// Body/query are forwarded verbatim — studentId is passed by frontend (JWT has no
/// student_id claim; one parent may have multiple students).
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

    // 2. GET /api/homework/{id} — homework detail (studentId passed via query)
    [HttpGet("{id:guid}")]
    public Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        Proxy("GET", $"homework/{id}", ct);

    // 3. GET /api/homework — list (studentId/subject/status/page/size via query)
    [HttpGet]
    public Task<IActionResult> List(CancellationToken ct) =>
        Proxy("GET", "homework", ct);

    // 6. POST /api/homework/{id}/submit — student submit homework
    [HttpPost("{id:guid}/submit")]
    public Task<IActionResult> Submit(Guid id, CancellationToken ct) =>
        Proxy("POST", $"homework/{id}/submit", ct);

    private async Task<IActionResult> Proxy(string method, string path, CancellationToken ct)
    {
        var result = await _proxy.ForwardAsync(method, path, ct);
        return result.ToActionResult();
    }
}
