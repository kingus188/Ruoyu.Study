using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service.Dtos;

namespace Ruoyu.Study.Student.Service;

/// <summary>
/// Image Upload HTTP 端点（17 个由 gRPC 17 RPC 1:1 迁移 + 1 个退回操作回查端点）。
/// 业务逻辑委托给 ImageUploadDomainService / IImageUploadRecordRepository / StudentProfileDomainService，
/// 与 StudentLearningServiceImpl 完全一致，仅做协议适配（proto → JSON）。
/// </summary>
public static partial class ImageUploadHttpEndpoints
{
    private const int MaxOperationIdLength = 128;

    private static readonly System.Text.RegularExpressions.Regex OperationIdPattern =
        new("^[A-Za-z0-9._:-]+$", System.Text.RegularExpressions.RegexOptions.Compiled);
    public static IEndpointRouteBuilder MapImageUploadHttpEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api").AddEndpointFilter<SourceFrozenHttpFilter>();

        // ===== Per-student upload operations (14) =====
        group.MapPost("/students/{studentId}/uploads", UploadImages);
        group.MapPost("/students/{studentId}/uploads/by-paths", UploadImages);
        group.MapGet("/students/{studentId}/uploads/{recordId:guid}", GetUploadRecord);
        group.MapGet("/students/{studentId}/uploads", GetUploadRecords);
        group.MapDelete("/students/{studentId}/uploads/{recordId:guid}", DeleteUploadRecord);
        group.MapDelete("/students/{studentId}/uploads/{recordId:guid}/images/{index:int}", RemoveImageFromRecord);
        group.MapPost("/students/{studentId}/uploads/check-images", CheckImagesExist);
        group.MapPost("/students/{studentId}/uploads/returned", CreateReturnedRecord).RequireMistakeScope(app.ServiceProvider, "uploads.return");
        group.MapPost("/students/{studentId}/uploads/{recordId:guid}/reset-status", ResetUploadRecordStatus);
        group.MapPost("/students/{studentId}/uploads/{recordId:guid}/remove-images", RemoveImagesFromRecord);
        group.MapPost("/students/{studentId}/uploads/{recordId:guid}/mark-returned", MarkUploadRecordAsReturned);
        group.MapDelete("/students/{studentId}/uploads/{recordId:guid}/after-review", DeleteUploadRecordAfterReview);
        group.MapPost("/students/{studentId}/uploads/{recordId:guid}/append", AppendImagesToRecord);
        group.MapPost("/students/{studentId}/uploads/{recordId:guid}/rotate", RotateUploadImage);

        // ===== Global upload queries (3) =====
        group.MapGet("/uploads", GetAllUploadRecords);
        group.MapGet("/uploads/processing", GetProcessingUploadRecords);
        group.MapGet("/uploads/processing/scan", ScanProcessingUploadRecords).RequireMistakeScope(app.ServiceProvider, "uploads.scan");
        group.MapPost("/uploads/{recordId:guid}/remove-processed", RemoveProcessedImages).RequireMistakeScope(app.ServiceProvider, "uploads.remove");

        // ===== Returned record operation read-back (IKJEY4) =====
        group.MapGet("/uploads/returned/{operationId}", GetReturnedRecordOperation).RequireMistakeScope(app.ServiceProvider, "uploads.return");
        group.MapGet("/integrations/mistake/returns/{operationId}/receipt", GetReturnedReceiptAsync)
            .RequireMistakeScope(app.ServiceProvider, "uploads.return", always: true);

        return app;
    }

    // 1. POST /api/students/{studentId}/uploads — 上传图片（接受 staging paths）
    //    原 gRPC UploadImages 接受 proto bytes；HTTP 改为接受 staging paths（与 UploadImagesByPaths 相同模式）。
    private static async Task<IResult> UploadImages(
        string studentId,
        [FromBody] UploadImagesHttpRequest request,
        ImageUploadDomainService imageUploadService, HttpContext context)
    {
        if (string.IsNullOrWhiteSpace(studentId))
            return StudentHttpResponse.BadRequest("StudentId is required");

        if (request.StagingPaths.Count == 0)
            return StudentHttpResponse.BadRequest("At least one staging path is required");

        if (request.StagingPaths.Any(SharedOriginalKeys.IsReservedOrUnsafe)) return StudentHttpResponse.BadRequest("Invalid staging path.");
        if (SharedOriginalEndpoints.Enabled(context.RequestServices.GetRequiredService<IConfiguration>(), studentId))
        {
            try
            {
                var shared = await context.RequestServices.GetRequiredService<SharedOriginalIntake>().SubmitStagingAsync(studentId, request.StagingPaths, request.Comments, null, context.RequestAborted);
                return StudentHttpResponse.Ok(StudentDtoMapper.ToUploadImagesResponse(shared));
            }
            catch (ArgumentException) { return StudentHttpResponse.BadRequest("Invalid staged original."); }
        }
        var record = new ImageUploadRecordModel
        {
            StudentId = studentId,
            Comments = request.Comments
        };

        var result = await imageUploadService.UploadImagesFromStagingAsync(
            record, request.StagingPaths.ToList(), request.ClientHashes?.ToList()).ConfigureAwait(false);

        return StudentHttpResponse.Ok(StudentDtoMapper.ToUploadImagesResponse(result));
    }

    // 3. GET /api/students/{studentId}/uploads/{recordId} — 查询上传记录详情
    private static async Task<IResult> GetUploadRecord(
        string studentId,
        Guid recordId,
        ImageUploadDomainService imageUploadService)
    {
        if (string.IsNullOrWhiteSpace(studentId))
            return StudentHttpResponse.BadRequest("StudentId is required");

        var record = await imageUploadService.GetUploadRecordAsync(recordId, studentId).ConfigureAwait(false);
        if (record == null)
            return StudentHttpResponse.NotFound("Upload record not found");

        return StudentHttpResponse.Ok(StudentDtoMapper.ToUploadRecordDto(record));
    }

    // 4. GET /api/students/{studentId}/uploads — 查询上传记录列表
    private static async Task<IResult> GetUploadRecords(
        string studentId,
        [FromQuery] int? status,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        ImageUploadDomainService imageUploadService)
    {
        if (string.IsNullOrWhiteSpace(studentId))
            return StudentHttpResponse.BadRequest("StudentId is required");

        var (items, totalCount) = await imageUploadService.GetUploadRecordsAsync(
            studentId,
            status ?? 0,
            page ?? 0,
            pageSize ?? 0).ConfigureAwait(false);

        var result = new UploadRecordsPageResult
        {
            Items = items.Select(StudentDtoMapper.ToUploadRecordDto).ToList(),
            TotalCount = totalCount,
            Page = page ?? 0,
            PageSize = pageSize ?? 0
        };

        return StudentHttpResponse.Ok(result);
    }

    // 5. DELETE /api/students/{studentId}/uploads/{recordId} — 删除上传记录
    private static async Task<IResult> DeleteUploadRecord(
        string studentId,
        Guid recordId,
        [FromQuery] bool? deleteOssFiles,
        ImageUploadDomainService imageUploadService)
    {
        if (string.IsNullOrWhiteSpace(studentId))
            return StudentHttpResponse.BadRequest("StudentId is required");

        var success = await imageUploadService.DeleteUploadRecordAsync(
            recordId, studentId, deleteOssFiles ?? true).ConfigureAwait(false);

        if (!success)
            return StudentHttpResponse.BadRequest("Upload record not found or currently processing");

        return StudentHttpResponse.Ok();
    }

    // 6. DELETE /api/students/{studentId}/uploads/{recordId}/images/{index} — 删除记录中的单张图片
    private static async Task<IResult> RemoveImageFromRecord(
        string studentId,
        Guid recordId,
        int index,
        ImageUploadDomainService imageUploadService)
    {
        if (string.IsNullOrWhiteSpace(studentId))
            return StudentHttpResponse.BadRequest("StudentId is required");

        if (index < 0)
            return StudentHttpResponse.BadRequest("Image index must be non-negative");

        var result = await imageUploadService.RemoveImageFromRecordAsync(
            recordId, studentId, index).ConfigureAwait(false);

        var response = new RemoveImageFromRecordResponse
        {
            Success = result.Success,
            Message = result.Message ?? string.Empty,
            RecordDeleted = result.RecordDeleted,
            RemainingImageCount = result.RemainingImageCount
        };

        return StudentHttpResponse.Ok(response);
    }

    // 7. POST /api/students/{studentId}/uploads/check-images — 检查图片是否已存在
    private static async Task<IResult> CheckImagesExist(
        string studentId,
        [FromBody] CheckImagesExistRequest request,
        ImageUploadDomainService imageUploadService)
    {
        if (string.IsNullOrWhiteSpace(studentId))
            return StudentHttpResponse.BadRequest("StudentId is required");

        if (request.ImageHashes.Count == 0)
            return StudentHttpResponse.BadRequest("At least one image hash is required");

        var results = await imageUploadService.CheckImagesExistAsync(
            studentId, request.ImageHashes.ToList()).ConfigureAwait(false);

        var response = new CheckImagesExistResponse
        {
            Items = results.Select(r => new ImageExistenceInfoDto
            {
                ImageIndex = r.ImageIndex,
                Exists = r.Exists,
                UploadRecordId = r.UploadRecordId.ToString(),
                CreatedAt = r.CreatedAt == DateTimeOffset.MinValue
                    ? string.Empty
                    : r.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'")
            }).ToList()
        };

        return StudentHttpResponse.Ok(response);
    }

    // 8. POST /api/students/{studentId}/uploads/returned — 创建已退回记录
    private static async Task<IResult> CreateReturnedRecord(
        string studentId,
        [FromBody] CreateReturnedRecordRequest request,
        ImageUploadDomainService imageUploadService)
    {
        if (string.IsNullOrWhiteSpace(studentId))
            return StudentHttpResponse.BadRequest("StudentId is required");

        if (request.ImageEntries.Count == 0)
            return StudentHttpResponse.BadRequest("At least one image entry is required");

        // operationId is an idempotency key, not an authorization token: the
        // endpoint requires service authentication when the strict integration switch is enabled.
        if (request.OperationId is { } requestedOperation)
        {
            if (string.IsNullOrWhiteSpace(requestedOperation))
                return StudentHttpResponse.BadRequest("operationId must not be empty when present");
            if (requestedOperation.Length > MaxOperationIdLength)
                return StudentHttpResponse.BadRequest($"operationId must not exceed {MaxOperationIdLength} characters");
            if (!OperationIdPattern.IsMatch(requestedOperation))
                return StudentHttpResponse.BadRequest("operationId may only contain letters, digits, '.', '_', ':' and '-'");
        }

        if (request.ImageEntries.Any(e => SharedOriginalKeys.IsReservedOrUnsafe(e.Path))) return StudentHttpResponse.BadRequest("Invalid return source.");
        var imageEntries = request.ImageEntries
            .Select(e => new ImagePathEntry { Path = e.Path, Type = e.Type })
            .ToList();

        var result = await imageUploadService.CreateReturnedRecordAsync(
            studentId,
            imageEntries,
            request.Comments ?? string.Empty,
            request.ReturnReason,
            request.OperationId).ConfigureAwait(false);

        if (result.Outcome == Domain.Services.ReturnedRecordOperationOutcome.Conflict)
            return StudentHttpResponse.Conflict(result.ErrorMessage ?? "operationId conflict");

        var response = new CreateReturnedRecordResponse
        {
            Success = result.Outcome is Domain.Services.ReturnedRecordOperationOutcome.Created
                or Domain.Services.ReturnedRecordOperationOutcome.Replayed,
            Replayed = result.Outcome == Domain.Services.ReturnedRecordOperationOutcome.Replayed,
            ErrorMessage = result.ErrorMessage ?? string.Empty,
            Record = result.Record == null ? null : StudentDtoMapper.ToUploadRecordDto(result.Record)
        };

        return StudentHttpResponse.Ok(response);
    }

    // 8b. GET /api/uploads/returned/{operationId} — 回查退回操作终态（IKJEY4）
    private static async Task<IResult> GetReturnedRecordOperation(
        string operationId,
        ImageUploadDomainService imageUploadService)
    {
        if (string.IsNullOrWhiteSpace(operationId))
            return StudentHttpResponse.BadRequest("operationId must not be empty when present");
        if (operationId.Length > MaxOperationIdLength)
            return StudentHttpResponse.BadRequest($"operationId must not exceed {MaxOperationIdLength} characters");
        if (!OperationIdPattern.IsMatch(operationId))
            return StudentHttpResponse.BadRequest("operationId may only contain letters, digits, '.', '_', ':' and '-'");

        var summary = await imageUploadService.GetReturnedRecordOperationAsync(operationId).ConfigureAwait(false);
        if (summary == null)
            return StudentHttpResponse.NotFound("Returned record operation not found");

        var response = new ReturnedRecordOperationResponse
        {
            OperationId = summary.OperationId,
            StudentId = summary.StudentId,
            UploadRecordId = summary.UploadRecordId.ToString(),
            CreatedAt = summary.CreatedAt == DateTimeOffset.MinValue
                ? string.Empty
                : summary.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"),
            Record = summary.Record == null ? null : StudentDtoMapper.ToUploadRecordDto(summary.Record)
        };

        return StudentHttpResponse.Ok(response);
    }

    private static async Task<IResult> GetReturnedReceiptAsync(string operationId,
        ImageUploadDomainService imageUploadService, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(operationId) || operationId.Length > MaxOperationIdLength
            || operationId.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('.' or '_' or ':' or '-')))
            return ReturnedReceiptError("invalid_operation_id", 400);
        try
        {
            var receipt = await imageUploadService.GetReturnedReceiptAsync(operationId, cancellationToken).ConfigureAwait(false);
            if (receipt == null) return ReturnedReceiptError("return_receipt_not_found", 404);
            return StudentHttpResponse.Ok(new ReturnedReceiptResponse
            {
                OperationId = receipt.OperationId,
                StudentId = receipt.StudentId,
                UploadRecordId = receipt.UploadRecordId.ToString(),
                CreatedAt = receipt.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"),
                PayloadDigest = receipt.PayloadDigest
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return ReturnedReceiptError("return_receipt_unavailable", 503); }
    }

    private static IResult ReturnedReceiptError(string errorKind, int statusCode) =>
        Results.Json(new { success = false, errorKind }, statusCode: statusCode);

    // 9. POST /api/students/{studentId}/uploads/{recordId}/reset-status — 重置上传记录状态
    private static async Task<IResult> ResetUploadRecordStatus(
        string studentId,
        Guid recordId,
        [FromBody] ResetUploadRecordStatusRequest request,
        ImageUploadDomainService imageUploadService)
    {
        if (string.IsNullOrWhiteSpace(studentId))
            return StudentHttpResponse.BadRequest("StudentId is required");

        var targetStatus = (Domain.Services.UploadStatus)request.TargetStatus;
        var success = await imageUploadService.ResetUploadRecordStatusAsync(
            recordId, studentId, targetStatus).ConfigureAwait(false);

        if (!success)
            return StudentHttpResponse.NotFound("Upload record not found");

        return StudentHttpResponse.Ok();
    }

    // 10. POST /api/students/{studentId}/uploads/{recordId}/remove-images — 批量删除记录中的图片
    private static async Task<IResult> RemoveImagesFromRecord(
        string studentId,
        Guid recordId,
        [FromBody] RemoveImagesFromRecordRequest request,
        ImageUploadDomainService imageUploadService)
    {
        if (string.IsNullOrWhiteSpace(studentId))
            return StudentHttpResponse.BadRequest("StudentId is required");

        var result = await imageUploadService.RemoveImagesFromRecordAsync(
            recordId, studentId, request.ImagePaths.ToList()).ConfigureAwait(false);

        var response = new RemoveImagesFromRecordResponse
        {
            Success = result.Success,
            ErrorMessage = result.ErrorMessage ?? string.Empty,
            RecordDeleted = result.RecordDeleted,
            RemainingImageCount = result.RemainingImageCount
        };

        return StudentHttpResponse.Ok(response);
    }

    // 11. POST /api/students/{studentId}/uploads/{recordId}/mark-returned — 标记上传记录为已退回
    private static async Task<IResult> MarkUploadRecordAsReturned(
        string studentId,
        Guid recordId,
        [FromBody] MarkUploadRecordAsReturnedRequest request,
        ImageUploadDomainService imageUploadService)
    {
        if (string.IsNullOrWhiteSpace(studentId))
            return StudentHttpResponse.BadRequest("StudentId is required");

        var success = await imageUploadService.MarkUploadRecordAsReturnedAsync(
            recordId, studentId, request.Comments ?? string.Empty, request.ReturnReason).ConfigureAwait(false);

        if (!success)
            return StudentHttpResponse.BadRequest("Upload record not found or cannot be returned");

        return StudentHttpResponse.Ok();
    }

    // 12. DELETE /api/students/{studentId}/uploads/{recordId}/after-review — 审核后删除上传记录
    private static async Task<IResult> DeleteUploadRecordAfterReview(
        string studentId,
        Guid recordId,
        ImageUploadDomainService imageUploadService)
    {
        if (string.IsNullOrWhiteSpace(studentId))
            return StudentHttpResponse.BadRequest("StudentId is required");

        var success = await imageUploadService.DeleteUploadRecordAfterReviewAsync(
            recordId, studentId).ConfigureAwait(false);

        if (!success)
            return StudentHttpResponse.NotFound("Upload record not found");

        return StudentHttpResponse.Ok();
    }

    // 13. POST /api/students/{studentId}/uploads/{recordId}/append — 追加图片到记录
    private static async Task<IResult> AppendImagesToRecord(
        string studentId,
        Guid recordId,
        [FromBody] AppendImagesToRecordRequest request,
        ImageUploadDomainService imageUploadService, HttpContext context)
    {
        if (string.IsNullOrWhiteSpace(studentId))
            return StudentHttpResponse.BadRequest("StudentId is required");

        if (request.StagingPaths.Count == 0)
            return StudentHttpResponse.BadRequest("At least one staging path is required");

        if (request.StagingPaths.Any(SharedOriginalKeys.IsReservedOrUnsafe)) return StudentHttpResponse.BadRequest("Invalid staging path.");
        if (SharedOriginalEndpoints.Enabled(context.RequestServices.GetRequiredService<IConfiguration>(), studentId))
        {
            try
            {
                var shared = await context.RequestServices.GetRequiredService<SharedOriginalIntake>().SubmitStagingAsync(studentId, request.StagingPaths, null, recordId, context.RequestAborted);
                return StudentHttpResponse.Ok(StudentDtoMapper.ToAppendImagesResponse(shared));
            }
            catch (ArgumentException) { return StudentHttpResponse.BadRequest("Invalid staged original."); }
        }
        var result = await imageUploadService.AppendImagesToRecordAsync(
            recordId,
            studentId,
            request.StagingPaths.ToList(),
            request.ClientHashes?.ToList()).ConfigureAwait(false);

        return StudentHttpResponse.Ok(StudentDtoMapper.ToAppendImagesResponse(result));
    }

    // 14. POST /api/students/{studentId}/uploads/{recordId}/rotate — 旋转上传图片
    private static async Task<IResult> RotateUploadImage(
        string studentId,
        Guid recordId,
        [FromBody] RotateUploadImageRequest request,
        ImageUploadDomainService imageUploadService)
    {
        if (string.IsNullOrWhiteSpace(studentId))
            return StudentHttpResponse.BadRequest("StudentId is required");

        var success = await imageUploadService.RotateUploadImageAsync(
            recordId, studentId, request.ImageIndex, request.Rotation).ConfigureAwait(false);

        if (!success)
            return StudentHttpResponse.BadRequest("Failed to rotate image");

        return StudentHttpResponse.Ok();
    }

    // 15. GET /api/uploads — 全局上传记录分页查询（支持无 studentId）
    private static async Task<IResult> GetAllUploadRecords(
        [FromQuery] string? studentId,
        [FromQuery] int? status,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        IImageUploadRecordRepository uploadRecordRepository,
        StudentProfileDomainService profileService)
    {
        var normalizedPage = Math.Max(page ?? 1, 1);
        var normalizedPageSize = Math.Clamp(pageSize is > 0 ? pageSize.Value : 20, 1, 100);

        var studentIdFilter = string.IsNullOrWhiteSpace(studentId) ? null : studentId;
        var statusFilter = (status.HasValue && status.Value != 0) ? status.Value : -1;

        List<ImageUploadRecordModel> items;
        int totalCount;

        if (studentIdFilter != null)
        {
            (items, totalCount) = await uploadRecordRepository.GetListAsync(
                studentIdFilter, statusFilter, normalizedPage, normalizedPageSize).ConfigureAwait(false);
        }
        else
        {
            items = new List<ImageUploadRecordModel>();
            totalCount = 0;

            var allStudents = await profileService.ListAsync(null, null, 1, 1000).ConfigureAwait(false);
            foreach (var student in allStudents.Items)
            {
                var (studentItems, studentTotal) = await uploadRecordRepository.GetListAsync(
                    student.Id.ToString(), statusFilter, 1, 1000).ConfigureAwait(false);
                items.AddRange(studentItems);
                totalCount += studentTotal;
            }

            items = items.OrderByDescending(r => r.CreatedAt)
                .Skip((normalizedPage - 1) * normalizedPageSize)
                .Take(normalizedPageSize)
                .ToList();
        }

        var result = new UploadRecordsPageResult
        {
            Items = items.Select(StudentDtoMapper.ToUploadRecordDto).ToList(),
            TotalCount = totalCount,
            Page = normalizedPage,
            PageSize = normalizedPageSize
        };

        return StudentHttpResponse.Ok(result);
    }

    // 16. GET /api/uploads/processing — 查询处理中的上传记录
    private static async Task<IResult> GetProcessingUploadRecords(
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        ImageUploadDomainService imageUploadService)
    {
        var normalizedPage = Math.Max(page ?? 1, 1);
        var normalizedPageSize = Math.Clamp(pageSize is > 0 ? pageSize.Value : 20, 1, 100);

        var (items, totalCount) = await imageUploadService.GetProcessingUploadRecordsAsync(
            normalizedPage, normalizedPageSize).ConfigureAwait(false);

        var result = new UploadRecordsPageResult
        {
            Items = items.Select(StudentDtoMapper.ToUploadRecordDto).ToList(),
            TotalCount = totalCount,
            Page = normalizedPage,
            PageSize = normalizedPageSize
        };

        return StudentHttpResponse.Ok(result);
    }

    // 17. POST /api/uploads/{recordId}/remove-processed — 移除已处理的图片
    private static async Task<IResult> ScanProcessingUploadRecords(
        [FromQuery] string? cursor,
        [FromQuery] int? pageSize,
        ProcessingUploadScanService scanService,
        CancellationToken cancellationToken)
    {
        try
        {
            return StudentHttpResponse.Ok(await scanService.ScanAsync(cursor, pageSize ?? 50, cancellationToken)
                .ConfigureAwait(false));
        }
        catch (ArgumentException)
        {
            return StudentHttpResponse.BadRequest("Invalid cursor or page size.");
        }
    }

    private static async Task<IResult> RemoveProcessedImages(
        Guid recordId,
        [FromBody] RemoveProcessedImagesRequest request,
        ImageUploadDomainService imageUploadService)
    {
        if (request.ImagePaths.Count == 0)
            return StudentHttpResponse.BadRequest("At least one image path is required");

        var result = await imageUploadService.RemoveProcessedImagesAsync(
            recordId, request.ImagePaths.ToList()).ConfigureAwait(false);

        var response = new RemoveProcessedImagesResponse
        {
            Success = result.Success,
            RecordDeleted = result.RecordDeleted,
            RemainingImageCount = result.RemainingImageCount,
            ErrorKind = result.ErrorKind == Domain.Services.RemoveProcessedImagesErrorKind.UnknownRecord
                ? "unknown_record"
                : "none"
        };

        return StudentHttpResponse.Ok(response);
    }
}
