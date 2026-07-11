using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Homework.Domain.Models;
using Ruoyu.Study.Homework.Domain.Services;

namespace Ruoyu.Study.Homework.Service;

public static class PeriodicCheckInEndpoints
{
    public static void MapPeriodicCheckInEndpoints(this WebApplication app)
    {
        // BFF 是唯一鉴权边界：homework 服务信任 BFF，不加 RequireAuthorization()。
        // teacherId 由 BFF 从 JWT claims 解析后注入 body，homework 通过 ResolveTeacherId 读取。
        var admin = app.MapGroup("/api/admin/homework");
        var student = app.MapGroup("/api/student/homework");

        admin.MapPost("/periodic", CreatePeriodicTask);
        admin.MapGet("/{id:guid}/students-progress", GetStudentsProgress);
        admin.MapPost("/{id:guid}/review/{studentId:guid}", ReviewPeriodic);

        student.MapGet("/{id:guid}/calendar", GetCalendar);
        student.MapPost("/{id:guid}/daily-submit", DailySubmit);
    }

    private static async Task<IResult> CreatePeriodicTask(
        [FromBody] CreatePeriodicTaskRequest request,
        HttpContext httpContext,
        HomeworkDomainService service)
    {
        try
        {
            // teacherId 从 JWT claims 读取（ClaimTypes.NameIdentifier / "sub"）。
            // 兼容前端未传 teacherId 的旧场景：若 claims 中无值，回退到 request.TeacherId。
            var teacherId = ResolveTeacherId(httpContext, request.TeacherId);

            var homeworkIds = await service.CreatePeriodicTaskAsync(
                request.StudentIds,
                teacherId,
                request.Subject,
                request.Title,
                request.PeriodMode,
                request.PeriodDays,
                request.WindowDays,
                request.StartDate,
                request.ScoringModel ?? "completion_rate");

            return Results.Ok(new { homework_ids = homeworkIds.ConvertAll(id => id.ToString()) });
        }
        catch (HomeworkValidationException ex)
        {
            return Results.BadRequest(new { success = false, message = ex.Message, errorCode = "HOMEWORK_VALIDATION_ERROR" });
        }
    }

    /// <summary>
    /// 从 JWT claims 解析 teacherId（ClaimTypes.NameIdentifier 或 "sub" claim）。
    /// 若 claims 中无有效值，回退到 request body 中的 TeacherId（向后兼容）。
    /// </summary>
    private static Guid ResolveTeacherId(HttpContext httpContext, Guid? fallback)
    {
        // ClaimTypes.NameIdentifier 在 JWT inbound 映射后会从 "sub" claim 还原
        var claimValue = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                         ?? httpContext.User.FindFirst("sub")?.Value;

        if (Guid.TryParse(claimValue, out var parsed) && parsed != Guid.Empty)
            return parsed;

        if (fallback.HasValue && fallback.Value != Guid.Empty)
            return fallback.Value;

        return Guid.Empty;
    }

    private static async Task<IResult> GetCalendar(
        Guid id, Guid studentId, HomeworkDomainService service)
    {
        try
        {
            var calendar = await service.GetCalendarAsync(id, studentId);
            return Results.Ok(calendar);
        }
        catch (HomeworkValidationException ex)
        {
            if (ex.Message.Contains("not found"))
                return Results.NotFound(new { success = false, message = ex.Message, errorCode = "HOMEWORK_NOT_FOUND" });
            return Results.BadRequest(new { success = false, message = ex.Message, errorCode = "HOMEWORK_NOT_PERIODIC" });
        }
    }

    private static async Task<IResult> DailySubmit(
        Guid id, [FromBody] DailySubmitRequest request, HomeworkDomainService service)
    {
        try
        {
            var submission = await service.DailySubmitAsync(
                id, request.StudentId, request.SubDate, request.ImagePaths);
            return Results.Ok(submission);
        }
        catch (HomeworkValidationException ex)
        {
            if (ex.Message.Contains("not found"))
                return Results.NotFound(new { success = false, message = ex.Message, errorCode = "HOMEWORK_NOT_FOUND" });
            if (ex.Message.Contains("not the owner"))
                return Results.Json(new { success = false, message = ex.Message, errorCode = "HOMEWORK_NOT_OWNER" }, statusCode: 403);
            return Results.BadRequest(new { success = false, message = ex.Message, errorCode = "HOMEWORK_NOT_PERIODIC" });
        }
    }

    private static async Task<IResult> GetStudentsProgress(
        Guid id, HomeworkDomainService service)
    {
        try
        {
            var progress = await service.GetStudentsProgressAsync(id);
            return Results.Ok(progress);
        }
        catch (HomeworkValidationException ex)
        {
            if (ex.Message.Contains("not found"))
                return Results.NotFound(new { success = false, message = ex.Message, errorCode = "HOMEWORK_NOT_FOUND" });
            return Results.BadRequest(new { success = false, message = ex.Message, errorCode = "HOMEWORK_NOT_PERIODIC" });
        }
    }

    private static async Task<IResult> ReviewPeriodic(
        Guid id, Guid studentId, [FromBody] ReviewPeriodicRequest request,
        HomeworkDomainService service)
    {
        try
        {
            var success = await service.ReviewPeriodicAsync(
                id, studentId, request.ReviewerId, request.DailyScores, request.OverallComment);
            if (!success)
                return Results.NotFound(new { success = false, message = "Homework not found", errorCode = "HOMEWORK_NOT_FOUND" });
            return Results.Ok(new { success = true });
        }
        catch (HomeworkValidationException ex)
        {
            return Results.BadRequest(new { success = false, message = ex.Message, errorCode = "HOMEWORK_NOT_PERIODIC" });
        }
    }
}

// Request DTOs
public class CreatePeriodicTaskRequest
{
    public List<string> StudentIds { get; set; } = new();
    /// <summary>
    /// 可选：前端不再传递 teacherId（由后端从 JWT claims 解析）。
    /// 保留为 nullable 仅为向后兼容旧客户端。
    /// </summary>
    public Guid? TeacherId { get; set; }
    public int Subject { get; set; }
    public string? Title { get; set; }
    public string PeriodMode { get; set; } = "window_grace";
    public int PeriodDays { get; set; }
    public int WindowDays { get; set; }
    public DateOnly StartDate { get; set; }
    public string? ScoringModel { get; set; }
}

public class DailySubmitRequest
{
    public Guid StudentId { get; set; }
    public DateOnly SubDate { get; set; }
    public List<string> ImagePaths { get; set; } = new();
}

public class ReviewPeriodicRequest
{
    public string ReviewerId { get; set; } = string.Empty;
    public List<DailyScoreInput> DailyScores { get; set; } = new();
    public string? OverallComment { get; set; }
}
