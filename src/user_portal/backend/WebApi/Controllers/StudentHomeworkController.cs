using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Services;

namespace WebApi.Controllers;

/// <summary>
/// 学生 BFF 代理 — Periodic homework student 端点（homework:5009/api/student/homework/*）。
/// 全部 [Authorize]，BFF 是唯一鉴权边界。不透传 JWT，body/query 原样转发。
/// studentId 由前端 body 传递。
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

    // GET /api/student/homework/{id}/calendar — 打卡日历
    [HttpGet("{id:guid}/calendar")]
    public async Task<IActionResult> GetCalendar(Guid id, CancellationToken ct)
    {
        var response = await _proxy.ForwardAsync("GET", $"api/student/homework/{id}/calendar", null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // POST /api/student/homework/{id}/daily-submit — 每日打卡
    [HttpPost("{id:guid}/daily-submit")]
    public async Task<IActionResult> DailySubmit(Guid id, CancellationToken ct)
    {
        var content = await _proxy.ReadBodyAsContentAsync(ct);
        var response = await _proxy.ForwardAsync("POST", $"api/student/homework/{id}/daily-submit", content, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }
}
