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
/// HTTP endpoints for VocabularyPlan homework: a homework type that references a vocabulary
/// learning plan by id. Homework stores the reference only; plan parameters, progress and
/// statistics stay owned by the Vocabulary Learning context (ADR-0019).
///
/// As with the other admin endpoints, the BFF is the authorization boundary: teacherId is
/// injected by the trusted Teacher Portal BFF, which also validates the teacher's English
/// subject permission, the managed-student relationship and plan ownership before calling.
/// </summary>
public static class VocabularyPlanEndpoints
{
    public static void MapVocabularyPlanEndpoints(this WebApplication app)
    {
        var admin = app.MapGroup("/api/admin/homework");

        admin.MapPost("/vocabulary-plan", CreateVocabularyPlanAsync);
        admin.MapPost("/vocabulary-plan/by-plan-ids", GetByPlanIdsAsync);
    }

    // POST /api/admin/homework/vocabulary-plan: assign vocabulary plan homework.
    private static async Task<IResult> CreateVocabularyPlanAsync(
        [FromBody] CreateVocabularyPlanHomeworkHttpRequest request,
        HomeworkDomainService service)
    {
        if (string.IsNullOrWhiteSpace(request.TeacherId)
            || !Guid.TryParse(request.TeacherId, out var teacherId)
            || teacherId == Guid.Empty)
        {
            return HomeworkHttpResponse.BadRequest("HOMEWORK_TEACHER_ID_REQUIRED", "缺少教师ID");
        }

        if (string.IsNullOrWhiteSpace(request.OperationId)
            || !Guid.TryParse(request.OperationId, out var operationId)
            || operationId == Guid.Empty)
        {
            return HomeworkHttpResponse.BadRequest("HOMEWORK_INVALID_REQUEST", "operationId 缺失或不是合法 GUID");
        }

        if (request.Items == null || request.Items.Count == 0)
            return HomeworkHttpResponse.BadRequest("HOMEWORK_STUDENT_IDS_REQUIRED", "缺少学生ID");

        var items = new List<VocabularyPlanAssignmentItem>();
        foreach (var item in request.Items)
        {
            if (item == null
                || string.IsNullOrWhiteSpace(item.StudentId)
                || !Guid.TryParse(item.StudentId, out var studentId)
                || studentId == Guid.Empty)
            {
                return HomeworkHttpResponse.BadRequest("HOMEWORK_STUDENT_IDS_REQUIRED", "缺少学生ID");
            }

            if (string.IsNullOrWhiteSpace(item.PlanId)
                || !Guid.TryParse(item.PlanId, out var planId)
                || planId == Guid.Empty)
            {
                return HomeworkHttpResponse.BadRequest("HOMEWORK_INVALID_REQUEST", "planId 缺失或不是合法 GUID");
            }

            items.Add(new VocabularyPlanAssignmentItem
            {
                StudentId = item.StudentId.Trim(),
                PlanId = planId
            });
        }

        try
        {
            var homeworkIds = await service.CreateVocabularyPlanHomeworkAsync(
                teacherId, request.Title, request.AssignmentInstructions, items, operationId);

            return HomeworkHttpResponse.Ok(new { homework_ids = homeworkIds.ConvertAll(id => id.ToString()) });
        }
        catch (HomeworkValidationException ex)
        {
            return MapDomainException(ex);
        }
    }

    // POST /api/admin/homework/vocabulary-plan/by-plan-ids: look up assigned homework by plan.
    private static async Task<IResult> GetByPlanIdsAsync(
        [FromBody] GetVocabularyPlanByPlanIdsHttpRequest request,
        HomeworkDomainService service)
    {
        if (request.PlanIds == null || request.PlanIds.Count == 0)
            return HomeworkHttpResponse.BadRequest("HOMEWORK_INVALID_REQUEST", "planIds 不能为空");

        if (request.PlanIds.Count > 100)
            return HomeworkHttpResponse.BadRequest("HOMEWORK_INVALID_REQUEST", "planIds 每次最多 100 个");

        var planIds = new List<Guid>();
        foreach (var planId in request.PlanIds)
        {
            if (string.IsNullOrWhiteSpace(planId)
                || !Guid.TryParse(planId, out var parsed)
                || parsed == Guid.Empty)
            {
                return HomeworkHttpResponse.BadRequest("HOMEWORK_INVALID_REQUEST", "planId 缺失或不是合法 GUID");
            }

            planIds.Add(parsed);
        }

        try
        {
            var items = await service.GetVocabularyPlanByPlanIdsAsync(planIds);
            return HomeworkHttpResponse.Ok(new { items, totalCount = items.Count });
        }
        catch (HomeworkValidationException ex)
        {
            return MapDomainException(ex);
        }
    }

    /// <summary>
    /// Maps a structured <see cref="HomeworkValidationException"/> to an IResult using its
    /// stable <see cref="HomeworkValidationException.ErrorCode"/>, mirroring the mapping used by
    /// PeriodicCheckInEndpoints plus the VocabularyPlan 409 conflict codes.
    /// </summary>
    private static IResult MapDomainException(HomeworkValidationException ex)
    {
        return ex.ErrorCode switch
        {
            "HOMEWORK_PLAN_ALREADY_ASSIGNED" or "HOMEWORK_OPERATION_CONFLICT"
                => HomeworkHttpResponse.Conflict(ex.ErrorCode, ex.Message),
            "HOMEWORK_NOT_FOUND" => HomeworkHttpResponse.NotFound(ex.ErrorCode, ex.Message),
            "HOMEWORK_NOT_OWNER" or "HOMEWORK_FORBIDDEN" or "HOMEWORK_NOT_TEACHER"
                or "HOMEWORK_TASK_NOT_OWNED" or "HOMEWORK_SUBJECT_NOT_ASSIGNED"
                or "HOMEWORK_STUDENT_NOT_MANAGED"
                => HomeworkHttpResponse.Forbidden(ex.ErrorCode, ex.Message),
            _ => HomeworkHttpResponse.BadRequest(ex.ErrorCode, ex.Message),
        };
    }
}

// ===== HTTP Request DTOs =====

public class CreateVocabularyPlanHomeworkHttpRequest
{
    /// <summary>
    /// Internal teacher identifier injected by the trusted Teacher Portal BFF.
    /// </summary>
    public string TeacherId { get; set; } = string.Empty;

    public string? Title { get; set; }

    public string? AssignmentInstructions { get; set; }

    public List<VocabularyPlanAssignmentHttpRequest>? Items { get; set; }

    /// <summary>Idempotency key of the assignment request; identical replays are free.</summary>
    public string OperationId { get; set; } = string.Empty;
}

public class VocabularyPlanAssignmentHttpRequest
{
    public string StudentId { get; set; } = string.Empty;

    public string PlanId { get; set; } = string.Empty;
}

public class GetVocabularyPlanByPlanIdsHttpRequest
{
    public List<string>? PlanIds { get; set; }
}
