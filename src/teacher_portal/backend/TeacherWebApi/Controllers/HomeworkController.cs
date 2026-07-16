using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

/// <summary>
/// 教师 BFF 代理 — Normal homework 端点（homework:5009/api/homework/*）。
/// 全部 [Authorize]，BFF 是唯一鉴权边界。不透传 JWT，body/query 原样转发。
/// studentId 由前端传；teacherId 不在此 controller 处理（仅 periodic create 在 AdminHomeworkController 注入）。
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

    // 1. POST /api/homework — 创建通用作业
    [HttpPost]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var content = await _proxy.ReadBodyAsContentAsync(ct);
        var response = await _proxy.ForwardAsync("POST", "api/homework", content, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // 2. GET /api/homework/{id} — 作业详情
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var response = await _proxy.ForwardAsync("GET", $"api/homework/{id}", null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // 3. GET /api/homework — 列表查询
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var response = await _proxy.ForwardAsync("GET", "api/homework", null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // 4. PUT /api/homework/{id} — 更新作业
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, CancellationToken ct)
    {
        var content = await _proxy.ReadBodyAsContentAsync(ct);
        var response = await _proxy.ForwardAsync("PUT", $"api/homework/{id}", content, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // 5. DELETE /api/homework/{id} — 删除作业
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var response = await _proxy.ForwardAsync("DELETE", $"api/homework/{id}", null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // 7. POST /api/homework/{id}/review — 教师批阅
    [HttpPost("{id:guid}/review")]
    public async Task<IActionResult> Review(Guid id, CancellationToken ct)
    {
        var content = await _proxy.ReadBodyAsContentAsync(ct);
        var response = await _proxy.ForwardAsync("POST", $"api/homework/{id}/review", content, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // 9. GET /api/homework/{id}/process-history — 流程日志
    [HttpGet("{id:guid}/process-history")]
    public async Task<IActionResult> GetHistory(Guid id, CancellationToken ct)
    {
        var response = await _proxy.ForwardAsync("GET", $"api/homework/{id}/process-history", null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }
}
