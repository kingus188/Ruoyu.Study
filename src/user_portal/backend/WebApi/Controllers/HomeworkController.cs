using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Services;

namespace WebApi.Controllers;

/// <summary>
/// 学生 BFF 代理 — Normal homework 端点（homework:5009/api/homework/*）。
/// 全部 [Authorize]，BFF 是唯一鉴权边界。不透传 JWT，body/query 原样转发。
/// studentId 由前端传（JWT 无 student_id claim，家长可有多学生）。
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

    // 2. GET /api/homework/{id} — 作业详情（studentId 通过 query 传递）
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var response = await _proxy.ForwardAsync("GET", $"api/homework/{id}", null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // 3. GET /api/homework — 列表查询（studentId/subject/status/page/size 通过 query 传递）
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var response = await _proxy.ForwardAsync("GET", "api/homework", null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // 6. POST /api/homework/{id}/submit — 学生提交作业
    [HttpPost("{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken ct)
    {
        var content = await _proxy.ReadBodyAsContentAsync(ct);
        var response = await _proxy.ForwardAsync("POST", $"api/homework/{id}/submit", content, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }
}
