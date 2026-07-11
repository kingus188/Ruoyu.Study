using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Homework.Contract.Protos;
using Ruoyu.Study.Homework.Domain.Models;
using Ruoyu.Study.Homework.Domain.Services;

namespace Ruoyu.Study.Homework.Service;

/// <summary>
/// Normal 作业 9 个 HTTP 端点（由 gRPC 9 RPC 1:1 迁移，按 ADR-003 C3）。
/// 业务逻辑调用 HomeworkDomainService；gRPC HomeworkServiceImpl 迁移窗口期保留不动、不扩。
/// </summary>
public static partial class NormalHttpEndpoints
{
    public static void MapNormalHttpEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/homework");

        group.MapPost("/", CreateAsync);
        group.MapGet("/{id:guid}", GetAsync);
        group.MapGet("/", ListAsync);
        group.MapPut("/{id:guid}", UpdateAsync);
        group.MapDelete("/{id:guid}", DeleteAsync);
        group.MapPost("/{id:guid}/submit", SubmitAsync);
        group.MapPost("/{id:guid}/review", ReviewAsync);
        group.MapPost("/{id:guid}/process-log", LogProcessAsync);
        group.MapGet("/{id:guid}/process-history", GetHistoryAsync);
    }

    // 1. POST /api/homework — 创建作业
    private static async Task<IResult> CreateAsync(
        [FromBody] CreateHomeworkHttpRequest request,
        HomeworkDomainService service)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            return Results.BadRequest(new { success = false, message = "缺少学生ID", errorCode = "HOMEWORK_STUDENT_IDS_REQUIRED" });

        if (request.Subject < 0 || request.Subject > 9)
            return Results.BadRequest(new { success = false, message = "学科值无效（有效范围：0-9）", errorCode = "HOMEWORK_INVALID_SUBJECT" });

        if (request.Grade < 0 || request.Grade > 12)
            return Results.BadRequest(new { success = false, message = "年级值无效（有效范围：0-12）", errorCode = "HOMEWORK_INVALID_GRADE" });

        var hasImages = request.ImagePaths is { Count: > 0 };
        var hasComments = !string.IsNullOrWhiteSpace(request.Comments);
        if (!hasImages && !hasComments)
            return Results.BadRequest(new { success = false, message = "作业图片和备注不能同时为空，至少需要提供一项", errorCode = "HOMEWORK_IMAGE_OR_COMMENT_REQUIRED" });

        var homework = new HomeworkModel
        {
            StudentId = request.StudentId,
            Subject = request.Subject,
            Grade = request.Grade,
            Title = request.Title,
            HomeworkType = HomeworkTypeConstants.Normal,
            Deadline = request.Deadline
        };

        try
        {
            var (created, _) = await service.CreateHomeworkAsync(
                homework,
                hasImages ? request.ImagePaths : null,
                request.Comments);

            return Results.Ok(new { homework_id = created.Id.ToString() });
        }
        catch (HomeworkValidationException ex)
        {
            return Results.BadRequest(new { success = false, message = ex.Message, errorCode = "HOMEWORK_VALIDATION_ERROR" });
        }
    }

    // 2. GET /api/homework/{id} — 查询作业详情
    private static async Task<IResult> GetAsync(
        Guid id, [FromQuery] string? studentId, HomeworkDomainService service)
    {
        var (homework, detail) = await service.GetHomeworkAsync(id);
        if (homework == null)
            return Results.NotFound(new { success = false, message = "作业不存在", errorCode = "HOMEWORK_NOT_FOUND" });

        // studentId 校验：若提供则必须匹配（避免越权查看他人作业）
        if (!string.IsNullOrEmpty(studentId) && homework.StudentId != studentId)
            return Results.NotFound(new { success = false, message = "作业不存在", errorCode = "HOMEWORK_NOT_FOUND" });

        return Results.Ok(new HomeworkViewResponse
        {
            Id = homework.Id,
            StudentId = homework.StudentId,
            TeacherId = homework.TeacherId,
            Subject = homework.Subject,
            Grade = homework.Grade,
            Title = homework.Title,
            Status = homework.Status,
            Deadline = homework.Deadline,
            CreatedAt = homework.CreatedAt,
            UpdatedAt = homework.UpdatedAt,
            HomeworkType = homework.HomeworkType,
            Detail = detail != null ? new HomeworkDetailViewResponse
            {
                ImagePaths = detail.ImagePaths,
                Comments = detail.Comments
            } : null
        });
    }

    // 3. GET /api/homework — 列表查询
    private static async Task<IResult> ListAsync(
        [FromQuery] string? studentId,
        [FromQuery] int? subject,
        [FromQuery] int? grade,
        [FromQuery] int? status,
        [FromQuery] int? page,
        [FromQuery] int? size,
        HomeworkDomainService service)
    {
        // 与 DomainService 内部分页规范化保持一致（size<=0→10, size>100→100, page<=0→1）
        var normalizedPage = (page is null or <= 0) ? 1 : page.Value;
        var normalizedSize = size switch
        {
            null or <= 0 => 10,
            > 100 => 100,
            _ => size.Value
        };

        var (items, totalCount) = await service.GetHomeworkListAsync(
            studentId ?? string.Empty,
            subject ?? 0,
            grade ?? 0,
            status ?? 0,
            normalizedPage,
            normalizedSize);

        var totalPages = normalizedSize > 0 ? (totalCount + normalizedSize - 1) / normalizedSize : 0;

        return Results.Ok(new
        {
            items,
            pageMeta = new { page = normalizedPage, size = normalizedSize, totalCount, totalPages }
        });
    }

    // 4. PUT /api/homework/{id} — 更新作业
    private static async Task<IResult> UpdateAsync(
        Guid id, [FromBody] UpdateHomeworkHttpRequest request,
        HomeworkDomainService service)
    {
        try
        {
            var success = await service.UpdateHomeworkAsync(
                id,
                h =>
                {
                    if (request.Title != null) h.Title = request.Title;
                    if (request.Subject.HasValue) h.Subject = request.Subject.Value;
                    if (request.Grade.HasValue) h.Grade = request.Grade.Value;
                    if (request.Deadline.HasValue) h.Deadline = request.Deadline;
                },
                d =>
                {
                    if (request.Comments != null) d.Comments = request.Comments;
                });

            if (!success)
                return Results.NotFound(new { success = false, message = "作业不存在", errorCode = "HOMEWORK_NOT_FOUND" });

            return Results.Ok(new { success = true });
        }
        catch (HomeworkValidationException ex)
        {
            return Results.BadRequest(new { success = false, message = ex.Message, errorCode = "HOMEWORK_VALIDATION_ERROR" });
        }
    }

    // 5. DELETE /api/homework/{id} — 删除作业
    private static async Task<IResult> DeleteAsync(
        Guid id, HomeworkDomainService service)
    {
        var success = await service.DeleteHomeworkAsync(id);
        if (!success)
            return Results.NotFound(new { success = false, message = "作业不存在或状态不允许删除", errorCode = "HOMEWORK_NOT_FOUND" });

        return Results.Ok(new { success = true });
    }

    // 6. POST /api/homework/{id}/submit — 学生提交作业
    private static async Task<IResult> SubmitAsync(
        Guid id, [FromBody] SubmitHomeworkHttpRequest request,
        HomeworkDomainService service)
    {
        var hasImages = request.ImagePaths is { Count: > 0 };
        var hasComments = !string.IsNullOrWhiteSpace(request.Comments);
        if (!hasImages && !hasComments)
            return Results.BadRequest(new { success = false, message = "作业图片和备注不能同时为空", errorCode = "HOMEWORK_IMAGE_OR_COMMENT_REQUIRED" });

        var success = await service.SubmitHomeworkAsync(
            id,
            request.StudentId,
            hasImages ? request.ImagePaths : null,
            request.Comments);

        if (!success)
            return Results.NotFound(new { success = false, message = "作业不存在或学生不匹配", errorCode = "HOMEWORK_NOT_FOUND" });

        return Results.Ok(new { success = true });
    }

    // 7. POST /api/homework/{id}/review — 教师批阅
    private static async Task<IResult> ReviewAsync(
        Guid id, [FromBody] ReviewHomeworkHttpRequest request,
        HomeworkDomainService service)
    {
        var success = await service.ReviewHomeworkAsync(
            id,
            request.ReviewerId,
            request.ReviewComments,
            request.Score);

        if (!success)
            return Results.NotFound(new { success = false, message = "作业不存在", errorCode = "HOMEWORK_NOT_FOUND" });

        return Results.Ok(new { success = true });
    }

    // 8. POST /api/homework/{id}/process-log — 记录流程日志
    private static async Task<IResult> LogProcessAsync(
        Guid id, [FromBody] LogHomeworkProcessHttpRequest request,
        HomeworkDomainService service)
    {
        var success = await service.LogHomeworkProcessAsync(
            id,
            request.StudentId,
            request.Action,
            request.Details ?? string.Empty);

        if (!success)
            return Results.NotFound(new { success = false, message = "作业不存在", errorCode = "HOMEWORK_NOT_FOUND" });

        return Results.Ok(new { success = true });
    }

    // 9. GET /api/homework/{id}/process-history — 查询流程日志
    private static async Task<IResult> GetHistoryAsync(
        Guid id, HomeworkDomainService service)
    {
        var logs = await service.GetHomeworkProcessHistoryAsync(id);
        return Results.Ok(new { items = logs });
    }
}

// ===== HTTP Request DTOs =====

public class CreateHomeworkHttpRequest
{
    public string StudentId { get; set; } = string.Empty;
    public int Subject { get; set; }
    public int Grade { get; set; }
    public string? Title { get; set; }
    public List<string>? ImagePaths { get; set; }
    public string? Comments { get; set; }
    public DateTimeOffset? Deadline { get; set; }
}

public class UpdateHomeworkHttpRequest
{
    public string? Title { get; set; }
    public int? Subject { get; set; }
    public int? Grade { get; set; }
    public string? Comments { get; set; }
    public DateTimeOffset? Deadline { get; set; }
}

public class SubmitHomeworkHttpRequest
{
    public string StudentId { get; set; } = string.Empty;
    public List<string>? ImagePaths { get; set; }
    public string? Comments { get; set; }
}

public class ReviewHomeworkHttpRequest
{
    public string ReviewerId { get; set; } = string.Empty;
    public string? ReviewComments { get; set; }
    public int Score { get; set; }
}

public class LogHomeworkProcessHttpRequest
{
    public string StudentId { get; set; } = string.Empty;
    public ProcessAction Action { get; set; }
    public string? Details { get; set; }
}

// ===== HTTP Response DTOs =====

public class HomeworkViewResponse
{
    public Guid Id { get; set; }
    public string StudentId { get; set; } = string.Empty;
    public Guid? TeacherId { get; set; }
    public int Subject { get; set; }
    public int Grade { get; set; }
    public string? Title { get; set; }
    public int Status { get; set; }
    public DateTimeOffset? Deadline { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public string HomeworkType { get; set; } = "Normal";
    public HomeworkDetailViewResponse? Detail { get; set; }
}

public class HomeworkDetailViewResponse
{
    public List<string> ImagePaths { get; set; } = new();
    public string? Comments { get; set; }
}
