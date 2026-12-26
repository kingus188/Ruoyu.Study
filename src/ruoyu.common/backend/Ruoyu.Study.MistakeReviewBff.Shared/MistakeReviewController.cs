using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using Ruoyu.Study.Common.Constants;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.MistakeBff.HttpClients;
using System.Security.Claims;
using Ruoyu.Study.MistakeReviewBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Emenda;

namespace Ruoyu.Study.MistakeReviewBff.Shared;

/// <summary>
/// Shared Mistake review/view endpoints used by the teacher portal.
/// Subject permission is delegated to <see cref="ISubjectResolver"/> so each Portal can
/// decide which subjects the current user is allowed to review/view.
/// </summary>
[Route("api/mistake")]
[ApiController]
public class MistakeReviewController : ControllerBase
{
    private readonly IMistakeHttpClient _mistakeClient;
    private readonly IStudentHttpClient _studentClient;
    private readonly ISubjectResolver _subjectResolver;
    private readonly ILogger<MistakeReviewController> _logger;
    private readonly WorksheetOutcomeReader? worksheetOutcomes;

    public MistakeReviewController(
        IMistakeHttpClient mistakeClient,
        IStudentHttpClient studentClient,
        ISubjectResolver subjectResolver,
        ILogger<MistakeReviewController> logger, WorksheetOutcomeReader? worksheetOutcomes = null)
    {
        _mistakeClient = mistakeClient;
        _studentClient = studentClient;
        _subjectResolver = subjectResolver;
        _logger = logger;
        this.worksheetOutcomes = worksheetOutcomes;
    }

    // Item-level endpoints deny staff who are not assigned to the item's subject (IKMFVO).
    private ObjectResult SubjectForbidden()
        => StatusCode(StatusCodes.Status403Forbidden, new
        {
            success = false,
            errorCode = "MISTAKE_SUBJECT_FORBIDDEN",
            message = "您没有该科目的查看权限",
        });

    [HttpGet("list")]
    public async Task<IActionResult> MistakeList(CancellationToken cancellationToken,
        [FromQuery, Range(0, GradeConstants.MaxValue)] int grade = 0)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return Ok(new MistakeListResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        var reviewerSubjects = await _subjectResolver.GetSubjectIdsAsync(User, cancellationToken);
        if (reviewerSubjects.Count == 0)
        {
            return Ok(new MistakeListResponse
            {
                Success = false,
                Message = "未分配科目，请联系管理员"
            });
        }

        var page = int.TryParse(Request.Query["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 20;
        if (pageSize <= 0) pageSize = 20;
        if (pageSize > 50) pageSize = 50;

        if (!TeacherListSubject.TrySelect(reviewerSubjects, Request.Query["subject"], out var selectedSubject))
            return SubjectForbidden();

        try
        {
            var grpcResponse = await _mistakeClient.GetMistakeItemListAsync(
                studentId,
                selectedSubject,
                grade,
                MistakeReviewStatus.Confirmed,
                page,
                pageSize,
                cancellationToken);

            var extraction = grpcResponse.Items.FirstOrDefault(item => reviewerSubjects.Contains(item.Subject)
                && ExtractionReviewScope.IsExtraction(item));
            if (extraction != null && (!string.Equals(extraction.StudentId, studentId, StringComparison.OrdinalIgnoreCase) ||
                !await ExtractionReviewScope.AllowsItemAsync(extraction, User, _studentClient, cancellationToken))) return Forbid();

            var totalCount = grpcResponse.PageMeta?.TotalCount ?? 0;
            var totalPages = pageSize > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 0;

            var items = grpcResponse.Items
                .Where(item => item.Subject == selectedSubject)
                .Where(item => string.Equals(item.StudentId, studentId, StringComparison.OrdinalIgnoreCase) || !ExtractionReviewScope.IsExtraction(item))
                .Select(item =>
            {
                var images = MistakeImages.ForDisplay(item, list: true);

                return new MistakeItem
                {
                    Id = item.Id,
                    ReviewStatus = (int)item.ReviewStatus,
                    SourceUploadId = item.SourceUploadId,
                    CreatedAt = item.CreatedAt,
                    Subject = item.Subject,
                    SubjectName = Mappings.SubjectToName(item.Subject),
                    Grade = item.Grade,
                    GradeName = Mappings.GradeToName(item.Grade),
                    QuestionText = item.Content.Statement,
                    Description = item.RootCause,
                    ThumbnailUrl = images.FirstOrDefault()?.DisplayUrl,
                    ImageUrl = images.FirstOrDefault()?.DisplayUrl,
                    ImageCount = images.Count,
                    ThumbnailUrls = images.Select(i => i.DisplayUrl).ToList(),
                    ImageUrls = images.Select(i => i.DetailUrl).ToList(),
                    FullscreenUrls = images.Select(i => i.FullscreenUrl).ToList(),
                    OriginalUrls = images.Select(i => i.OriginalUrl).ToList(),
                };
            }).ToList();

            return Ok(new MistakeListResponse
            {
                Success = true,
                Total = totalCount,
                TotalPages = totalPages,
                Page = page,
                PageSize = pageSize,
                Data = items,
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (EmendaResourceException failure)
        {
            return StatusCode(failure.StatusCode, new { success = false, errorCode = failure.ErrorCode });
        }
        catch (MistakeFailureException failure)
        {
            return StatusCode(failure.StatusCode, new { success = false, message = failure.PublicMessage });
        }
        catch (Exception)
        {
            _logger.LogWarning("Portal Mistake operation failed.");
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [Microsoft.AspNetCore.Authorization.Authorize]
    [HttpGet("{id:guid}/images/{index:int}")]
    [HttpPost("{id:guid}/images/{index:int}/print-figures")]
    public async Task<IActionResult> MistakeImage(Guid id, int index, [FromQuery] string? size,
        [FromServices] Ruoyu.Study.MistakeBff.HttpClients.Emenda.IEmendaHttpClient emenda, CancellationToken ct,
        [FromServices] WorksheetPrintImageClient? printImages = null)
    {
        Response.Headers.CacheControl = "no-store";
        var display = Ruoyu.Study.MistakeBff.HttpClients.Emenda.EmendaImageSize.Normalize(size);
        if (display is null) return BadRequest();
        var subjects = await _subjectResolver.GetSubjectIdsAsync(User, ct);
        if (subjects.Count == 0) return SubjectForbidden();
        try
        {
            var item = await _mistakeClient.GetMistakeItemAsync(id.ToString("D"), ct);
            if (item is null || item.Id != id.ToString("D") || index < 0 || index >= item.SourceRegions.Count) return NotFound();
            if (!subjects.Contains(item.Subject)) return SubjectForbidden();
            if (!string.Equals(Request.Query["studentId"], item.StudentId, StringComparison.OrdinalIgnoreCase)) return NotFound();
            // Extraction pictures moved here from the Emenda routes; keep their staff-to-student association.
            if (!await ExtractionReviewScope.AllowsItemAsync(item, User, _studentClient, ct))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, errorCode = "EMENDA_FORBIDDEN" });
            if (ExtractionReviewScope.IsExtraction(item) && item.ReviewStatus != MistakeReviewStatus.Confirmed) return NotFound();
            var image = await MistakeImages.ReadAsync(emenda, item, index, display, ct);
            if (HttpMethods.IsPost(Request.Method))
            {
                if (printImages is null) return StatusCode(503);
                var figures = await printImages.CreateAsync(image.Bytes, image.MediaType, item.Content.Statement, ct);
                return figures is null ? NoContent() : new JsonResult(new { figures });
            }
            return File(image.Bytes, image.MediaType);
        }
        // Deleted tasks or retired crops answer 404 upstream; scope lookups keep their explicit status.
        catch (Ruoyu.Study.MistakeBff.HttpClients.Emenda.EmendaFailureException failure) when (failure.StatusCode is 400 or 404) { return StatusCode(failure.StatusCode); }
        catch (WorksheetPrintImageClient.Failure failure)
        {
            _logger.LogWarning("Worksheet print image unavailable. Reason: {Reason}; status: {StatusCode}.", failure.Reason, failure.StatusCode);
            return StatusCode(failure.StatusCode);
        }
        catch (Ruoyu.Study.PortalAuthBff.Shared.Emenda.EmendaResourceException failure) { return StatusCode(failure.StatusCode, new { success = false, errorCode = failure.ErrorCode }); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { return StatusCode(504); }
        catch (Exception) { return StatusCode(502); }
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetMistake(string id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var reviewerSubjects = await _subjectResolver.GetSubjectIdsAsync(User, cancellationToken);
        if (reviewerSubjects.Count == 0)
            return SubjectForbidden();

        try
        {
            var grpcResponse = await _mistakeClient.GetMistakeItemAsync(id, cancellationToken);
            if (grpcResponse == null)
            {
                return NotFound(new { success = false, message = "错题不存在" });
            }
            if (!reviewerSubjects.Contains(grpcResponse.Subject))
            {
                return SubjectForbidden();
            }

            if (!await ExtractionReviewScope.AllowsItemAsync(grpcResponse, User, _studentClient, cancellationToken)) return Forbid();

            if (ExtractionReviewScope.IsExtraction(grpcResponse) && grpcResponse.ReviewStatus != MistakeReviewStatus.Confirmed) return NotFound();
            var images = MistakeImages.ForDisplay(grpcResponse);

            var data = new
            {
                id = grpcResponse.Id,
                studentId = grpcResponse.StudentId,
                subject = grpcResponse.Subject,
                subjectName = Mappings.SubjectToName(grpcResponse.Subject),
                grade = grpcResponse.Grade,
                gradeName = Mappings.GradeToName(grpcResponse.Grade),
                rootCause = grpcResponse.RootCause,
                questionText = grpcResponse.Content.Statement,
                studentAnswer = grpcResponse.Content.StudentAnswer,
                referenceAnswer = grpcResponse.Content.ReferenceAnswer,
                evidence = grpcResponse.Content.Evidence,
                explanation = grpcResponse.Content.Explanation,
                knowledgePoints = grpcResponse.Content.KnowledgePoints,
                worksheetOutcome = worksheetOutcomes == null ? null : await worksheetOutcomes.ReadAsync(grpcResponse, cancellationToken),
                sourceUploadId = grpcResponse.SourceUploadId,
                reviewStatus = (int)grpcResponse.ReviewStatus,
                createdAt = grpcResponse.CreatedAt,
                imageUrl = images.FirstOrDefault()?.DisplayUrl,
                thumbnailUrl = images.FirstOrDefault()?.ThumbnailUrl,
                imageUrls = images.Select(i => i.DisplayUrl).ToList(),
                thumbnailUrls = images.Select(i => i.ThumbnailUrl).ToList(),
                fullscreenUrls = images.Select(i => i.FullscreenUrl).ToList(),
                originalUrls = images.Select(i => i.OriginalUrl).ToList(),
                sourceRegions = grpcResponse.SourceRegions.Select(r => new
                {
                    sourceImagePath = r.SourceImagePath,
                    boundingBox = r.BoundingBox != null ? new
                    {
                        x1 = r.BoundingBox.X1,
                        y1 = r.BoundingBox.Y1,
                        x2 = r.BoundingBox.X2,
                        y2 = r.BoundingBox.Y2
                    } : null
                }).ToList()
            };

            return Ok(new { success = true, data });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (EmendaResourceException failure)
        {
            return StatusCode(failure.StatusCode, new { success = false, errorCode = failure.ErrorCode });
        }
        catch (MistakeFailureException failure)
        {
            return StatusCode(failure.StatusCode, new { success = false, message = failure.PublicMessage });
        }
        catch (Exception)
        {
            _logger.LogWarning("Portal Mistake operation failed.");
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }
}
