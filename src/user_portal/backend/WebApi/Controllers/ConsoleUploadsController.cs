using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.AdminConsole;
using WebApi.Services;

namespace WebApi.Controllers;

/// <summary>
/// Upload Record handling in the User Portal console (ADR-0030): list and preview, reset the
/// status, rotate or remove an image, and assign images to new mistake items. Student owns the
/// records; Mistake owns the items and checks that the administrator may create them.
/// </summary>
[ApiController]
[Route("api/console/uploads")]
[Authorize(Policy = AdminConsoleDefaults.PolicyName)]
public sealed class ConsoleUploadsController(
    ConsoleStudentClient students,
    ConsoleMistakeClient mistakes,
    AdminConsoleAccessToken accessToken,
    ILogger<ConsoleUploadsController> logger) : ControllerBase
{
    /// <summary>Student's upload statuses an administrator may set (1 待处理, 2 处理中, 5 已退回).</summary>
    internal static readonly int[] ResettableStatuses = [1, 2, 5];

    private const int StudentNameConcurrency = 6;
    // Each group is one synchronous Mistake call; keep a whole request well inside proxy timeouts.
    private const int MaxAssignments = 10;
    private const int MaxImagesPerGroup = 100;
    private const int MaxCommentLength = 2000;

    [HttpGet]
    public Task<ObjectResult> List(
        [FromQuery] int? status, [FromQuery] Guid? studentId, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) => Run(async () =>
    {
        var size = pageSize is > 0 ? Math.Min(pageSize.Value, 100) : 20;
        var result = await students.ListUploadsAsync(studentId?.ToString(), status, Math.Max(page ?? 1, 1), size, ct);
        var names = await StudentNamesAsync(result.Items.Select(r => r.StudentId), ct);

        return AdminConsoleResults.Ok(new
        {
            items = result.Items.Select(r => new
            {
                r.Id,
                r.StudentId,
                studentName = names.GetValueOrDefault(r.StudentId),
                r.Status,
                imageCount = r.ImageEntries?.Count ?? 0,
                comments = Blank(r.Comments),
                returnReason = Blank(r.ReturnReason),
                createdAt = Blank(r.CreatedAt),
                updatedAt = Blank(r.UpdatedAt),
            }),
            total = result.TotalCount,
            page = result.Page,
            pageSize = result.PageSize,
        });
    });

    [HttpGet("{studentId:guid}/{recordId:guid}")]
    public Task<ObjectResult> Detail(Guid studentId, Guid recordId, CancellationToken ct) => Run(async () =>
    {
        var record = await students.GetUploadAsync(studentId, recordId, ct);
        var names = await StudentNamesAsync([record.StudentId], ct);
        return AdminConsoleResults.Ok(Present(record, names.GetValueOrDefault(record.StudentId)));
    });

    [HttpPost("{studentId:guid}/{recordId:guid}/reset-status")]
    public Task<ObjectResult> ResetStatus(Guid studentId, Guid recordId, [FromBody] ResetConsoleUploadRequest request, CancellationToken ct) => Run(async () =>
    {
        if (!ResettableStatuses.Contains(request.TargetStatus)) return AdminConsoleResults.Invalid("目标状态不正确");
        await students.ResetUploadStatusAsync(studentId, recordId, request.TargetStatus, ct);
        return AdminConsoleResults.Ok();
    });

    [HttpPost("{studentId:guid}/{recordId:guid}/rotate")]
    public Task<ObjectResult> Rotate(Guid studentId, Guid recordId, [FromBody] RotateConsoleUploadRequest request, CancellationToken ct) => Run(async () =>
    {
        if (request.ImageIndex < 0) return AdminConsoleResults.Invalid("图片序号不正确");
        if (request.Rotation is not (90 or 180 or 270)) return AdminConsoleResults.Invalid("只能旋转 90、180 或 270 度");
        if (await StaleImageAsync(studentId, recordId, request.ImageIndex, request.ExpectedPath, ct) is { } stale) return stale;
        await students.RotateUploadImageAsync(studentId, recordId, request.ImageIndex, request.Rotation, ct);
        return AdminConsoleResults.Ok();
    }, invalid: "无法旋转这张图片：处理中的记录不能旋转，或记录已经变化，请刷新后重试");

    /// <summary>Removes one image. <paramref name="path"/> is the image the page showed at that position.</summary>
    [HttpDelete("{studentId:guid}/{recordId:guid}/images/{imageIndex:int}")]
    public Task<ObjectResult> RemoveImage(Guid studentId, Guid recordId, int imageIndex, [FromQuery] string? path, CancellationToken ct) => Run(async () =>
    {
        if (imageIndex < 0) return AdminConsoleResults.Invalid("图片序号不正确");
        if (await StaleImageAsync(studentId, recordId, imageIndex, path, ct) is { } stale) return stale;
        var result = await students.RemoveUploadImageAsync(studentId, recordId, imageIndex, ct);
        if (!result.Success) return AdminConsoleResults.Invalid("无法删除这张图片，请刷新后重试");
        return AdminConsoleResults.Ok(new { result.RecordDeleted, result.RemainingImageCount });
    });

    /// <summary>
    /// Creates mistake items, one group at a time. Each group names image positions of the
    /// record the page showed; the content revision it carries makes Mistake refuse the group if
    /// the record changed since. Groups after a failed one are not attempted.
    /// </summary>
    [HttpPost("{studentId:guid}/{recordId:guid}/assign")]
    public Task<ObjectResult> Assign(Guid studentId, Guid recordId, [FromBody] AssignConsoleUploadRequest request, CancellationToken ct) => Run(async () =>
    {
        if (!Guid.TryParse(request.ContentRevision, out var revision) || revision == Guid.Empty)
            return AdminConsoleResults.Invalid("记录版本缺失，请刷新后重试");
        if (request.Groups is not { Count: >= 1 and <= MaxAssignments })
            return AdminConsoleResults.Invalid($"请提交 1 到 {MaxAssignments} 组错题");
        foreach (var group in request.Groups)
        {
            if (group is null || group.RequestKey == Guid.Empty) return AdminConsoleResults.Invalid("分组缺少请求编号，请刷新后重试");
            if (group.Subject is < 1 or > 9) return AdminConsoleResults.Invalid("请选择学科");
            if (group.Grade is < 1 or > 12) return AdminConsoleResults.Invalid("请选择年级");
            if (group.ImageIndices is not { Count: > 0 }) return AdminConsoleResults.Invalid("每组至少选择一张图片");
            if (group.ImageIndices.Count > MaxImagesPerGroup) return AdminConsoleResults.Invalid($"每组最多 {MaxImagesPerGroup} 张图片");
            if (group.Comments?.Length > MaxCommentLength) return AdminConsoleResults.Invalid($"备注不能超过 {MaxCommentLength} 个字");
        }
        if (request.Groups.Select(g => g.RequestKey).Distinct().Count() != request.Groups.Count)
            return AdminConsoleResults.Invalid("分组请求编号重复，请刷新后重试");

        var token = await accessToken.GetAsync(HttpContext);
        if (token is null) return AdminConsoleResults.Fail(401, "unauthorized", "登录已过期，请重新登录");

        // The current record decides which image each position means; a changed record stops here.
        var record = await students.GetUploadAsync(studentId, recordId, ct);
        if (!string.Equals(record.ContentRevision, revision.ToString(), StringComparison.OrdinalIgnoreCase)
            && !(Guid.TryParse(record.ContentRevision, out var current) && current == revision))
            return AdminConsoleResults.Fail(409, "record_changed", "上传记录已经变化，请刷新后重新选择图片");
        var entries = record.ImageEntries ?? [];

        // Every group is checked before the first one is sent, so a refusal never follows created items.
        if (request.Groups.Any(g => g.ImageIndices!.Any(i => i < 0 || i >= entries.Count)))
            return AdminConsoleResults.Fail(409, "record_changed", "上传记录已经变化，请刷新后重新选择图片");
        if (request.Groups.Any(g => g.ImageIndices!.Any(i => !string.Equals(entries[i].Type, "mistake", StringComparison.OrdinalIgnoreCase))))
            return AdminConsoleResults.Invalid("只有错题图片可以分配为错题");

        var results = new List<object>();
        var stopped = false;
        // Managed first; Mistake answers intake_disabled while its source intake is off, and then
        // the rest of this request uses the legacy form, as Ruoyu.Admin did without managed mode.
        var managed = true;
        foreach (var group in request.Groups)
        {
            if (stopped)
            {
                results.Add(new { group.RequestKey, state = "not_attempted", createdItemIds = Array.Empty<string>(), errorKind = (string?)null });
                continue;
            }
            var paths = group.ImageIndices!.Distinct().Select(i => entries[i].Path).ToList();

            var outcome = await mistakes.SubmitAsync(token, studentId, recordId, revision, group.RequestKey,
                group.Subject, group.Grade, paths, Blank(group.Comments), managed, ct);
            if (outcome.Outcome == ConsoleAssignOutcome.IntakeDisabled && managed)
            {
                managed = false;
                outcome = await mistakes.SubmitAsync(token, studentId, recordId, revision, group.RequestKey,
                    group.Subject, group.Grade, paths, Blank(group.Comments), managed, ct);
            }
            results.Add(new
            {
                group.RequestKey,
                state = outcome.Outcome switch
                {
                    ConsoleAssignOutcome.Created => "created",
                    ConsoleAssignOutcome.NotAuthorized => "not_authorized",
                    ConsoleAssignOutcome.Rejected => "rejected",
                    ConsoleAssignOutcome.IntakeDisabled => "rejected",
                    _ => "unavailable",
                },
                createdItemIds = outcome.CreatedItemIds,
                outcome.ErrorKind,
            });
            stopped = outcome.Outcome != ConsoleAssignOutcome.Created;
        }

        return AdminConsoleResults.Ok(new { completed = !stopped, mode = managed ? "managed" : "legacy", groups = results });
    });

    private object Present(ConsoleUploadRecord record, string? studentName) => new
    {
        record.Id,
        record.StudentId,
        studentName,
        record.Status,
        contentRevision = Blank(record.ContentRevision),
        images = (record.ImageEntries ?? []).Select((e, i) => new
        {
            index = i,
            e.Path,
            e.Type,
        }),
        comments = Blank(record.Comments),
        returnReason = Blank(record.ReturnReason),
        createdAt = Blank(record.CreatedAt),
        updatedAt = Blank(record.UpdatedAt),
    };

    /// <summary>A 409 when the image at <paramref name="index"/> is no longer the one the page showed.</summary>
    private async Task<ObjectResult?> StaleImageAsync(Guid studentId, Guid recordId, int index, string? expectedPath, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(expectedPath)) return AdminConsoleResults.Invalid("缺少图片路径，请刷新后重试");
        var entries = (await students.GetUploadAsync(studentId, recordId, ct)).ImageEntries ?? [];
        return index < entries.Count && string.Equals(entries[index].Path, expectedPath, StringComparison.Ordinal)
            ? null
            : AdminConsoleResults.Fail(409, "record_changed", "上传记录已经变化，请刷新后重试");
    }

    private async Task<Dictionary<string, string>> StudentNamesAsync(IEnumerable<string> ids, CancellationToken ct)
    {
        var names = new System.Collections.Concurrent.ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var unique = ids.Where(id => Guid.TryParse(id, out _)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        await Parallel.ForEachAsync(unique,
            new ParallelOptions { MaxDegreeOfParallelism = StudentNameConcurrency, CancellationToken = ct },
            async (id, token) =>
            {
                try
                {
                    names[id] = (await students.GetAsync(Guid.Parse(id), token)).Name;
                }
                catch (ConsoleUpstreamException)
                {
                    // The row shows the student id instead.
                }
            });
        return new Dictionary<string, string>(names, StringComparer.OrdinalIgnoreCase);
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private async Task<ObjectResult> Run(Func<Task<ObjectResult>> action, string? invalid = null)
    {
        try
        {
            return await action();
        }
        catch (ConsoleUpstreamException ex)
        {
            logger.LogWarning("Console upload call to Student failed: {Status}", ex.StatusCode?.ToString() ?? "unreachable");
            return ex.StatusCode switch
            {
                HttpStatusCode.NotFound => AdminConsoleResults.NotFound("上传记录不存在，可能已被删除"),
                HttpStatusCode.Conflict => AdminConsoleResults.Fail(409, "source_frozen", "这条记录正在交给错题处理，暂时不能修改"),
                HttpStatusCode.BadRequest => AdminConsoleResults.Invalid(invalid ?? "学生服务没有接受这次修改，请刷新后重试"),
                _ => AdminConsoleResults.Unavailable("学生服务暂时不可用，请稍后重试"),
            };
        }
    }
}

public sealed record ResetConsoleUploadRequest(int TargetStatus);

public sealed record RotateConsoleUploadRequest(int ImageIndex, int Rotation, string? ExpectedPath);

public sealed record AssignConsoleUploadGroup(Guid RequestKey, int Subject, int Grade, IReadOnlyList<int>? ImageIndices, string? Comments);

public sealed record AssignConsoleUploadRequest(string? ContentRevision, IReadOnlyList<AssignConsoleUploadGroup>? Groups);
