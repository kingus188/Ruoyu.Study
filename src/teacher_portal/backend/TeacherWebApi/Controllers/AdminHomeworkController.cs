using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

/// <summary>
/// 教师 BFF 代理 — Periodic homework admin 端点（homework:5009/api/admin/homework/*）。
/// 全部 [Authorize]，BFF 是唯一鉴权边界。不透传 JWT。
/// periodic create 时 BFF 从 JWT claims 读取 teacherId 注入 body（homework 服务 ResolveTeacherId 走 fallback）。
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

    // POST /api/admin/homework/periodic — 创建打卡任务
    // BFF 从 JWT claims 读取 teacherId 注入 body（前端不传 teacherId）
    [HttpPost("periodic")]
    public async Task<IActionResult> CreatePeriodic(CancellationToken ct)
    {
        // 读取前端 body
        Request.EnableBuffering();
        Request.Body.Position = 0;
        using var reader = new StreamReader(Request.Body, Encoding.UTF8, leaveOpen: true);
        var body = await reader.ReadToEndAsync(ct);

        // 解析 JSON 并注入 teacherId
        var jsonNode = string.IsNullOrEmpty(body)
            ? new JsonObject()
            : JsonNode.Parse(body) as JsonObject ?? new JsonObject();

        var teacherId = ResolveTeacherIdFromClaims();
        if (teacherId.HasValue)
        {
            jsonNode["teacherId"] = teacherId.Value.ToString();
        }

        var content = new StringContent(jsonNode.ToJsonString(), Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        var response = await _proxy.ForwardAsync("POST", "api/admin/homework/periodic", content, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // GET /api/admin/homework/{id}/students-progress — 查看全部学生进度
    [HttpGet("{id:guid}/students-progress")]
    public async Task<IActionResult> GetStudentsProgress(Guid id, CancellationToken ct)
    {
        var response = await _proxy.ForwardAsync("GET", $"api/admin/homework/{id}/students-progress", null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // POST /api/admin/homework/{id}/review/{studentId} — 教师评审打卡
    [HttpPost("{id:guid}/review/{studentId:guid}")]
    public async Task<IActionResult> ReviewPeriodic(Guid id, Guid studentId, CancellationToken ct)
    {
        var content = await _proxy.ReadBodyAsContentAsync(ct);
        var response = await _proxy.ForwardAsync("POST", $"api/admin/homework/{id}/review/{studentId}", content, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    /// <summary>
    /// 从 JWT claims 解析 teacherId（ClaimTypes.NameIdentifier / "sub"）。
    /// </summary>
    private Guid? ResolveTeacherIdFromClaims()
    {
        var claimValue = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                         ?? User.FindFirst("sub")?.Value;

        if (Guid.TryParse(claimValue, out var parsed) && parsed != Guid.Empty)
            return parsed;
        return null;
    }
}
