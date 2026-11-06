using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.AdminConsole;
using Ruoyu.Study.MistakeBff.HttpClients;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

/// <summary>
/// Mistake Item administration in the Teacher Portal console (ADR-0030): query across students,
/// read one item with its source images, and correct its subject or grade. Mistake Learning owns
/// the items; every call carries the administrator's own SignaCore token.
/// </summary>
[ApiController]
[Route("teacher/api/console")]
[Authorize(Policy = AdminConsoleDefaults.PolicyName)]
public sealed class ConsoleMistakesController(
    ConsoleMistakeAdminClient mistakes,
    ConsoleStudentDirectory students,
    AdminConsoleAccessToken accessToken,
    ILogger<ConsoleMistakesController> logger) : ControllerBase
{
    private const int StudentNameConcurrency = 6;

    [HttpGet("students")]
    public async Task<ObjectResult> SearchStudents([FromQuery] string? name, CancellationToken ct)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0) return AdminConsoleResults.Invalid("请输入学生姓名");
        var found = await students.SearchAsync(trimmed, ct);
        return AdminConsoleResults.Ok(new { items = found.Select(s => new { s.Id, s.Name, s.Grade }) });
    }

    [HttpGet("mistakes")]
    public Task<ObjectResult> List(
        [FromQuery] Guid? studentId, [FromQuery] int? subject, [FromQuery] int? grade, [FromQuery] int? reviewStatus,
        [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) => Run(async token =>
    {
        if (subject is < 0 or > 9 || grade is < 0 or > 12 || reviewStatus is < 0 or > 3) return AdminConsoleResults.Invalid("筛选条件不正确");
        var size = pageSize is > 0 ? Math.Min(pageSize.Value, 100) : 20;
        var result = await mistakes.ListAsync(token, studentId?.ToString(), subject ?? 0, grade ?? 0, reviewStatus ?? 0, Math.Max(page ?? 1, 1), size, ct);
        var names = await NamesAsync(result.Items.Select(i => i.StudentId), ct);
        return AdminConsoleResults.Ok(new
        {
            items = result.Items.Select(i => Present(i, names.GetValueOrDefault(i.StudentId))),
            total = result.PageMeta.TotalCount,
            page = result.PageMeta.Page,
            pageSize = result.PageMeta.Size,
        });
    });

    [HttpGet("mistakes/{id:guid}")]
    public Task<ObjectResult> Detail(Guid id, CancellationToken ct) => Run(async token =>
    {
        var item = await mistakes.GetAsync(token, id, ct);
        var names = await NamesAsync([item.StudentId], ct);
        return AdminConsoleResults.Ok(Present(item, names.GetValueOrDefault(item.StudentId)));
    });

    /// <summary>Corrects the subject and grade, and moves the item to another student when asked. Mistake's edit is administrator-only.</summary>
    [HttpPut("mistakes/{id:guid}")]
    public Task<ObjectResult> Update(Guid id, [FromBody] UpdateConsoleMistakeRequest request, CancellationToken ct) => Run(async token =>
    {
        if (request.Subject is < 1 or > 9) return AdminConsoleResults.Invalid("请选择学科");
        if (request.Grade is < 1 or > 12) return AdminConsoleResults.Invalid("请选择年级");
        var item = await mistakes.UpdateAsync(token, id, request.Subject, request.Grade, request.StudentId, ct);
        var names = await NamesAsync([item.StudentId], ct);
        return AdminConsoleResults.Ok(Present(item, names.GetValueOrDefault(item.StudentId)));
    });

    private static object Present(MistakeItemDto item, string? studentName) => new
    {
        item.Id,
        item.StudentId,
        studentName,
        item.Subject,
        item.Grade,
        reviewStatus = (int)item.ReviewStatus,
        item.SourceUploadId,
        rootCause = string.IsNullOrWhiteSpace(item.RootCause) ? null : item.RootCause,
        images = item.SourceRegions.Select(r => r.SourceImagePath).Where(p => !string.IsNullOrEmpty(p)).Distinct().ToList(),
        createdAt = string.IsNullOrWhiteSpace(item.CreatedAt) ? null : item.CreatedAt,
    };

    private async Task<Dictionary<string, string>> NamesAsync(IEnumerable<string> ids, CancellationToken ct)
    {
        var names = new System.Collections.Concurrent.ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var unique = ids.Where(id => Guid.TryParse(id, out _)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        await Parallel.ForEachAsync(unique, new ParallelOptions { MaxDegreeOfParallelism = StudentNameConcurrency, CancellationToken = ct },
            async (id, token) =>
            {
                if (await students.NameAsync(Guid.Parse(id), token) is { } name) names[id] = name;
            });
        return new Dictionary<string, string>(names, StringComparer.OrdinalIgnoreCase);
    }

    private async Task<ObjectResult> Run(Func<string, Task<ObjectResult>> action)
    {
        var token = await accessToken.GetAsync(HttpContext);
        if (token is null) return AdminConsoleResults.Fail(401, "unauthorized", "登录已过期，请重新登录");
        try
        {
            return await action(token);
        }
        catch (ConsoleMistakeException ex)
        {
            logger.LogWarning("Console Mistake call failed: {Status} {ErrorKind}", ex.StatusCode?.ToString() ?? "unreachable", ex.ErrorKind ?? "-");
            return ex.StatusCode switch
            {
                HttpStatusCode.NotFound => AdminConsoleResults.NotFound("错题不存在，可能已被删除"),
                // The session outlived its access token's acceptance: sign in again.
                HttpStatusCode.Unauthorized => AdminConsoleResults.Fail(401, "unauthorized", "登录已过期，请重新登录"),
                HttpStatusCode.Forbidden => AdminConsoleResults.Fail(502, "mistake_not_authorized",
                    "错题服务没有接受管理员身份：请检查 Mistake 的 AdminAudience 是否包含教师门户管理端应用"),
                HttpStatusCode.BadRequest or HttpStatusCode.Conflict => AdminConsoleResults.Invalid("错题服务没有接受这次修改，请刷新后重试"),
                _ => AdminConsoleResults.Unavailable("错题服务暂时不可用，请稍后重试"),
            };
        }
    }
}

public sealed record UpdateConsoleMistakeRequest(int Subject, int Grade, Guid? StudentId = null);
