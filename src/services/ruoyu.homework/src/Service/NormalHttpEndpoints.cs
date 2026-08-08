using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Homework.Domain.Models;
using Ruoyu.Study.Homework.Domain.Services;

namespace Ruoyu.Study.Homework.Service;

/// <summary>
/// Nine HTTP endpoints for normal Homework operations, migrated from the retired gRPC surface.
/// Business logic is delegated to HomeworkDomainService and responses use HomeworkHttpResponse.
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
        group.MapPost("/{id:guid}/annotations", SaveAnnotationAsync);
        group.MapPost("/{id:guid}/annotations/{annotationId:guid}/rollback", RollbackAnnotationAsync);
        group.MapGet("/{id:guid}/annotations/{annotationId:guid}/revisions/{revisionId:guid}", GetAnnotationRevisionAsync);
        app.MapGet("/api/admin/homework/teacher/tasks", GetTeacherTasksAsync);
        app.MapGet("/api/admin/storage/image-references", GetImageReferencesAsync);
    }

    // POST /api/homework: create homework.
    private static async Task<IResult> CreateAsync(
        [FromBody] CreateHomeworkHttpRequest request,
        HomeworkDomainService service)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            return HomeworkHttpResponse.BadRequest("HOMEWORK_STUDENT_IDS_REQUIRED", "缺少学生ID");

        if (request.Subject < 0 || request.Subject > 9)
            return HomeworkHttpResponse.BadRequest("HOMEWORK_INVALID_SUBJECT", "学科值无效（有效范围：0-9）");

        if (!Guid.TryParse(request.TeacherId, out var teacherId) || teacherId == Guid.Empty)
            return HomeworkHttpResponse.BadRequest("HOMEWORK_TEACHER_ID_REQUIRED", "缺少教师ID");

        // Normal homework creation does not require images or comments; those belong to submission.

        var homework = new HomeworkModel
        {
            StudentId = request.StudentId,
            Subject = request.Subject,
            Title = request.Title,
            HomeworkType = HomeworkTypeConstants.Normal,
            TeacherId = teacherId,
            Deadline = request.Deadline
        };

        try
        {
            var (created, _) = await service.CreateHomeworkAsync(
                homework,
                request.ImagePaths,
                request.Comments);

            return HomeworkHttpResponse.Ok(new { homework_id = created.Id.ToString() });
        }
        catch (HomeworkValidationException ex)
        {
            return HomeworkHttpResponse.BadRequest(ex.ErrorCode, ex.Message);
        }
    }

    // GET /api/homework/{id}: get homework details.
    private static async Task<IResult> GetAsync(
        Guid id,
        [FromQuery] string? studentId,
        [FromQuery] Guid? teacherId,
        HomeworkDomainService service)
    {
        var (homework, detail) = await service.GetHomeworkAsync(id);
        if (homework == null)
            return HomeworkHttpResponse.NotFound("HOMEWORK_NOT_FOUND", "作业不存在");

        // When provided, studentId must match the homework owner.
        if (!string.IsNullOrEmpty(studentId) && homework.StudentId != studentId)
            return HomeworkHttpResponse.NotFound("HOMEWORK_NOT_FOUND", "作业不存在");
        if (teacherId.HasValue && homework.TeacherId != teacherId)
            return HomeworkHttpResponse.NotFound("HOMEWORK_NOT_FOUND", "作业不存在");

        var annotations = await service.GetAnnotationsAsync(id);
        var view = new HomeworkViewResponse
        {
            Id = homework.Id,
            StudentId = homework.StudentId,
            TeacherId = homework.TeacherId,
            Subject = homework.Subject,
            Title = homework.Title,
            Status = homework.Status,
            Deadline = homework.Deadline,
            CreatedAt = homework.CreatedAt,
            UpdatedAt = homework.UpdatedAt,
            HomeworkType = homework.HomeworkType,
            Detail = detail != null ? new HomeworkDetailViewResponse
            {
                ImagePaths = detail.ImagePaths,
                Comments = detail.SubmissionComments ?? detail.Comments,
                AssignmentInstructions = detail.AssignmentInstructions,
                SubmissionComments = detail.SubmissionComments,
                SubmittedAt = detail.SubmittedAt,
                Score = detail.Score,
                ReviewComments = detail.ReviewComments,
                ReviewedBy = detail.ReviewedBy,
                ReviewedAt = detail.ReviewedAt,
                Annotations = annotations.Select(ToAnnotationView).ToList(),
            } : null
        };

        return HomeworkHttpResponse.Ok(view);
    }

    private static async Task<IResult> SaveAnnotationAsync(
        Guid id, [FromBody] SaveHomeworkAnnotationHttpRequest request, HomeworkDomainService service)
    {
        try
        {
            var revision = await service.SaveAnnotationRevisionAsync(
                id, request.RevisionId, request.SourceImagePath, request.RenderedImagePath,
                request.DocumentJson, request.TeacherId, request.BaseRevisionNumber, request.ChangeKind);
            return HomeworkHttpResponse.Ok(ToRevisionView(revision));
        }
        catch (HomeworkValidationException ex)
        {
            return HomeworkHttpResponse.BadRequest(ex.ErrorCode, ex.Message);
        }
    }

    private static async Task<IResult> GetAnnotationRevisionAsync(
        Guid id, Guid annotationId, Guid revisionId, [FromQuery] Guid teacherId,
        HomeworkDomainService service)
    {
        try
        {
            var revision = await service.GetAnnotationRevisionAsync(id, annotationId, revisionId, teacherId);
            return HomeworkHttpResponse.Ok(ToRevisionView(revision));
        }
        catch (HomeworkValidationException ex)
        {
            return HomeworkHttpResponse.BadRequest(ex.ErrorCode, ex.Message);
        }
    }

    private static async Task<IResult> RollbackAnnotationAsync(
        Guid id, Guid annotationId, [FromBody] RollbackHomeworkAnnotationHttpRequest request,
        HomeworkDomainService service)
    {
        try
        {
            var revision = await service.RollbackAnnotationAsync(
                id, annotationId, request.TargetRevisionId, request.NewRevisionId,
                request.TeacherId, request.BaseRevisionNumber);
            return HomeworkHttpResponse.Ok(ToRevisionView(revision));
        }
        catch (HomeworkValidationException ex)
        {
            return HomeworkHttpResponse.BadRequest(ex.ErrorCode, ex.Message);
        }
    }

    private static HomeworkAnnotationViewResponse ToAnnotationView(HomeworkAnnotationModel annotation)
    {
        var models = annotation.Revisions.OrderByDescending(x => x.RevisionNumber).ToList();
        var current = models.FirstOrDefault(x => x.Id == annotation.CurrentRevisionId);
        return new HomeworkAnnotationViewResponse
        {
            Id = annotation.Id,
            SourceImagePath = annotation.SourceImagePath,
            CurrentRevisionId = annotation.CurrentRevisionId,
            CurrentRevisionNumber = annotation.CurrentRevisionNumber,
            CurrentRenderedImagePath = current?.RenderedImagePath,
            CurrentDocumentJson = current?.DocumentJson,
            Revisions = models.Select(x => ToRevisionView(x, includeDocument: x.Id == annotation.CurrentRevisionId)).ToList()
        };
    }

    private static HomeworkAnnotationRevisionViewResponse ToRevisionView(
        HomeworkAnnotationRevisionModel revision, bool includeDocument = true) => new()
    {
        Id = revision.Id,
        RevisionNumber = revision.RevisionNumber,
        BaseRevisionId = revision.BaseRevisionId,
        DocumentJson = includeDocument ? revision.DocumentJson : string.Empty,
        RenderedImagePath = revision.RenderedImagePath,
        ChangeKind = revision.ChangeKind,
        CreatedAt = revision.CreatedAt
    };

    // GET /api/homework: list homework.
    private static async Task<IResult> ListAsync(
        [FromQuery] string? studentId,
        [FromQuery] int? subject,
        [FromQuery] int? status,
        [FromQuery] int? page,
        [FromQuery] int? size,
        HomeworkDomainService service)
    {
        // Keep pagination normalization aligned with HomeworkDomainService.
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
            status ?? 0,
            normalizedPage,
            normalizedSize);

        var totalPages = normalizedSize > 0 ? (totalCount + normalizedSize - 1) / normalizedSize : 0;

        return HomeworkHttpResponse.Ok(new
        {
            items,
            pageMeta = new { page = normalizedPage, size = normalizedSize, totalCount, totalPages }
        });
    }

    // PUT /api/homework/{id}: update homework.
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
                    if (request.Deadline.HasValue) h.Deadline = request.Deadline;
                },
                d =>
                {
                    if (request.Comments != null) d.AssignmentInstructions = request.Comments;
                });

            if (!success)
                return HomeworkHttpResponse.NotFound("HOMEWORK_NOT_FOUND", "作业不存在");

            return HomeworkHttpResponse.Ok();
        }
        catch (HomeworkValidationException ex)
        {
            return HomeworkHttpResponse.BadRequest(ex.ErrorCode, ex.Message);
        }
    }

    // DELETE /api/homework/{id}: delete homework.
    private static async Task<IResult> DeleteAsync(
        Guid id, HomeworkDomainService service)
    {
        var success = await service.DeleteHomeworkAsync(id);
        if (!success)
            return HomeworkHttpResponse.NotFound("HOMEWORK_NOT_FOUND", "作业不存在或状态不允许删除");

        return HomeworkHttpResponse.Ok();
    }

    // POST /api/homework/{id}/submit: submit homework.
    private static async Task<IResult> SubmitAsync(
        Guid id, [FromBody] SubmitHomeworkHttpRequest request,
        HomeworkDomainService service)
    {
        var hasImages = request.ImagePaths is { Count: > 0 };
        var hasComments = !string.IsNullOrWhiteSpace(request.Comments);
        if (!hasImages && !hasComments)
            return HomeworkHttpResponse.BadRequest("HOMEWORK_IMAGE_OR_COMMENT_REQUIRED", "作业图片和备注不能同时为空");

        try
        {
            var success = await service.SubmitHomeworkAsync(
                id,
                request.StudentId,
                hasImages ? request.ImagePaths : null,
                request.Comments);

            if (!success)
                return HomeworkHttpResponse.NotFound("HOMEWORK_NOT_FOUND", "作业不存在或学生不匹配");

            return HomeworkHttpResponse.Ok();
        }
        catch (HomeworkValidationException ex)
        {
            return HomeworkHttpResponse.BadRequest(ex.ErrorCode, ex.Message);
        }
    }

    // POST /api/homework/{id}/review: review homework.
    private static async Task<IResult> ReviewAsync(
        Guid id, [FromBody] ReviewHomeworkHttpRequest request,
        HomeworkDomainService service)
    {
        try
        {
            var success = await service.ReviewHomeworkAsync(
                id,
                request.ReviewerId,
                request.ReviewComments,
                request.Score);

            if (!success)
                return HomeworkHttpResponse.NotFound("HOMEWORK_NOT_FOUND", "作业不存在");

            return HomeworkHttpResponse.Ok();
        }
        catch (HomeworkValidationException ex)
        {
            return HomeworkHttpResponse.BadRequest(ex.ErrorCode, ex.Message);
        }
    }

    // POST /api/homework/{id}/process-log: append a process log.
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
            return HomeworkHttpResponse.NotFound("HOMEWORK_NOT_FOUND", "作业不存在");

        return HomeworkHttpResponse.Ok();
    }

    // GET /api/homework/{id}/process-history: get process history.
    private static async Task<IResult> GetHistoryAsync(
        Guid id, HomeworkDomainService service)
    {
        var logs = await service.GetHomeworkProcessHistoryAsync(id);
        return HomeworkHttpResponse.Ok(new { items = logs });
    }

    private static async Task<IResult> GetTeacherTasksAsync(
        [FromQuery] Guid teacherId,
        [FromQuery] int? subject,
        [FromQuery] int? status,
        [FromQuery] string? homeworkType,
        [FromQuery] int? page,
        [FromQuery] int? size,
        HomeworkDomainService service)
    {
        var normalizedPage = page is null or <= 0 ? 1 : page.Value;
        var normalizedSize = size is null or <= 0 ? 20 : Math.Min(size.Value, 100);
        var (items, totalCount) = await service.GetTeacherTasksAsync(
            teacherId,
            subject ?? 0,
            status ?? 0,
            homeworkType,
            normalizedPage,
            normalizedSize);
        var totalPages = (totalCount + normalizedSize - 1) / normalizedSize;
        return HomeworkHttpResponse.Ok(new
        {
            items,
            pageMeta = new { page = normalizedPage, size = normalizedSize, totalCount, totalPages },
        });
    }

    private static async Task<IResult> GetImageReferencesAsync(
        [FromQuery] int? page,
        [FromQuery] int? size,
        HomeworkDomainService service)
    {
        var normalizedPage = page is null or <= 0 ? 1 : page.Value;
        var normalizedSize = size is null or <= 0 ? 500 : Math.Min(size.Value, 1000);
        var (paths, hasMore) = await service.GetImageReferencesAsync(normalizedPage, normalizedSize);
        return HomeworkHttpResponse.Ok(new { paths, page = normalizedPage, size = normalizedSize, hasMore });
    }
}

// ===== HTTP Request DTOs =====

public class CreateHomeworkHttpRequest
{
    public string StudentId { get; set; } = string.Empty;
    public string TeacherId { get; set; } = string.Empty;
    public int Subject { get; set; }
    public string? Title { get; set; }
    public List<string>? ImagePaths { get; set; }
    public string? Comments { get; set; }
    public DateTimeOffset? Deadline { get; set; }
}

public class UpdateHomeworkHttpRequest
{
    public string? Title { get; set; }
    public int? Subject { get; set; }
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

public class SaveHomeworkAnnotationHttpRequest
{
    public Guid RevisionId { get; set; }
    public string SourceImagePath { get; set; } = string.Empty;
    public string RenderedImagePath { get; set; } = string.Empty;
    public string DocumentJson { get; set; } = string.Empty;
    public Guid TeacherId { get; set; }
    public int BaseRevisionNumber { get; set; }
    public string ChangeKind { get; set; } = "save";
}

public class RollbackHomeworkAnnotationHttpRequest
{
    public Guid TargetRevisionId { get; set; }
    public Guid NewRevisionId { get; set; }
    public Guid TeacherId { get; set; }
    public int BaseRevisionNumber { get; set; }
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
    public string? AssignmentInstructions { get; set; }
    public string? SubmissionComments { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public int? Score { get; set; }
    public string? ReviewComments { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public List<HomeworkAnnotationViewResponse> Annotations { get; set; } = new();
}

public class HomeworkAnnotationViewResponse
{
    public Guid Id { get; set; }
    public string SourceImagePath { get; set; } = string.Empty;
    public Guid? CurrentRevisionId { get; set; }
    public int CurrentRevisionNumber { get; set; }
    public string? CurrentRenderedImagePath { get; set; }
    public string? CurrentDocumentJson { get; set; }
    public List<HomeworkAnnotationRevisionViewResponse> Revisions { get; set; } = new();
}

public class HomeworkAnnotationRevisionViewResponse
{
    public Guid Id { get; set; }
    public int RevisionNumber { get; set; }
    public Guid? BaseRevisionId { get; set; }
    public string DocumentJson { get; set; } = string.Empty;
    public string RenderedImagePath { get; set; } = string.Empty;
    public string ChangeKind { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}
