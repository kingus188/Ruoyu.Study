using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeUploadBff.Shared.Models;
using WebApi.Models;
using WebApi.Services;

namespace WebApi.Controllers;

[Route("api/mistake")]
[ApiController]
public class MistakeController : ControllerBase
{
    private readonly IMistakeHttpClient _mistakeClient;
    private readonly StudentAuthorizationService _studentAuthorization;
    private readonly ILogger<MistakeController> _logger;
    private readonly WorksheetOutcomeReader? worksheetOutcomes;

    public MistakeController(
        IMistakeHttpClient mistakeClient,
        StudentAuthorizationService studentAuthorization,
        ILogger<MistakeController> logger, WorksheetOutcomeReader? worksheetOutcomes = null)
    {
        _mistakeClient = mistakeClient;
        _studentAuthorization = studentAuthorization;
        _logger = logger;
        this.worksheetOutcomes = worksheetOutcomes;
    }

    [HttpGet("list")]
    public async Task<IActionResult> MistakeList(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new MistakeListResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        // Forward only a student the authenticated account may access, in canonical form.
        var canonicalStudentId = await _studentAuthorization.ValidateAsync(User, studentId, cancellationToken);
        if (canonicalStudentId == null)
        {
            return StudentAuthorizationService.StudentForbidden();
        }
        studentId = canonicalStudentId;

        Guid? examId = null;
        if (Request.Query.TryGetValue("examId", out var exam))
        {
            if (!Guid.TryParse(exam, out var parsed) || parsed == Guid.Empty)
                return BadRequest(new MistakeListResponse { Success = false, Message = "无效的试卷 ID" });
            examId = parsed;
        }

        var page = int.TryParse(Request.Query["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 10;
        if (pageSize <= 0) pageSize = 10;
        if (pageSize > 50) pageSize = 50;

        var subjectStr = Request.Query["subject"].ToString();
        var gradeStr = Request.Query["grade"].ToString();

        int subjectVal = 0;
        if (!string.IsNullOrWhiteSpace(subjectStr) && int.TryParse(subjectStr, out var sv) && sv > 0)
            subjectVal = sv;

        int gradeVal = 0;
        if (!string.IsNullOrWhiteSpace(gradeStr) && int.TryParse(gradeStr, out var gv) && gv > 0)
            gradeVal = gv;

        try
        {
            var response = examId is Guid sourceExam
                ? await _mistakeClient.GetMistakeItemListAsync(studentId, subjectVal, gradeVal,
                    MistakeReviewStatus.LearnerVisible, page, pageSize, cancellationToken, sourceExam)
                : await _mistakeClient.GetMistakeItemListAsync(studentId, subjectVal, gradeVal,
                    MistakeReviewStatus.LearnerVisible, page, pageSize, cancellationToken);

            var totalCount = response.PageMeta?.TotalCount ?? 0;
            var totalPages = pageSize > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 0;

            var items = response.Items.Select(item =>
            {
                var images = MistakeImages.ForDisplay(item, list: true);

                return new MistakeItem
                {
                    Id = item.Id,
                    CreatedAt = item.CreatedAt,
                    Subject = item.Subject,
                    SubjectName = Mappings.SubjectToName(item.Subject),
                    Grade = item.Grade,
                    GradeName = Mappings.GradeToName(item.Grade),
                    ThumbnailUrl = images.FirstOrDefault()?.DisplayUrl,
                    ImageUrl = images.FirstOrDefault()?.DisplayUrl,
                    ThumbnailUrls = images.Select(i => i.DisplayUrl).ToList(),
                    FullscreenUrls = images.Select(i => i.FullscreenUrl).ToList(),
                    OriginalUrls = images.Select(i => i.OriginalUrl).ToList(),
                    Description = item.RootCause,
                    QuestionText = MistakeSourceKind.IsManaged(item) ? item.Content.Statement : null,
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

    [HttpGet("{id}")]
    public async Task<IActionResult> GetMistake(string id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var item = await _mistakeClient.GetMistakeItemAsync(id, cancellationToken);

            if (item == null)
            {
                return Ok(new MistakeDetailResponse
                {
                    Success = false,
                    Message = "错题不存在或无权操作"
                });
            }

            // The item ID alone grants nothing: the item must belong to an accessible student.
            if (await _studentAuthorization.ValidateAsync(User, item.StudentId, cancellationToken) == null)
            {
                return StudentAuthorizationService.StudentForbidden();
            }

            var images = MistakeImages.ForDisplay(item);

            return Ok(new MistakeDetailResponse
            {
                Success = true,
                Data = new MistakeDetailItem
                {
                    SourceExam = item.SourceExam,
                    Id = item.Id,
                    CreatedAt = item.CreatedAt,
                    Subject = item.Subject,
                    SubjectName = Mappings.SubjectToName(item.Subject),
                    Grade = item.Grade,
                    GradeName = Mappings.GradeToName(item.Grade),
                    ImageUrls = images.Select(i => i.DisplayUrl).ToList(),
                    ThumbnailUrls = images.Select(i => i.ThumbnailUrl).ToList(),
                    FullscreenUrls = images.Select(i => i.FullscreenUrl).ToList(),
                    OriginalUrls = images.Select(i => i.OriginalUrl).ToList(),
                    Description = item.RootCause,
                    QuestionText = item.Content.Statement,
                    StudentAnswer = item.Content.StudentAnswer,
                    ReferenceAnswer = item.Content.ReferenceAnswer,
                    Explanation = item.Content.Explanation,
                    KnowledgePoints = item.Content.KnowledgePoints,
                    WorksheetOutcome = worksheetOutcomes == null ? null : await worksheetOutcomes.ReadAsync(item, cancellationToken),
                    Evidence = item.Content.Evidence,
                }
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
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
        var student = await _studentAuthorization.ResolveAsync(User, AiTutorStudentContext.RequestedId(HttpContext), ct);
        if (student is null) return StudentAuthorizationService.StudentForbidden();
        try
        {
            var item = await _mistakeClient.GetMistakeItemAsync(id.ToString("D"), ct);
            if (item is null || item.StudentId != student.Id || item.Id != id.ToString("D") || index < 0 || index >= item.SourceRegions.Count) return NotFound();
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
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { return StatusCode(504); }
        catch (Exception) { return StatusCode(502); }
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteMistake(string id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var item = await _mistakeClient.GetMistakeItemAsync(id, cancellationToken);

            if (item == null)
            {
                return Ok(new MistakeDeleteResponse
                {
                    Success = false,
                    Message = "错题不存在或无权操作"
                });
            }

            // Check ownership before the status branch so a foreign item never reveals its status.
            if (await _studentAuthorization.ValidateAsync(User, item.StudentId, cancellationToken) == null)
            {
                return StudentAuthorizationService.StudentForbidden();
            }

            if (item.ReviewStatus == MistakeReviewStatus.Confirmed)
            {
                return Ok(new MistakeDeleteResponse
                {
                    Success = false,
                    Message = "该错题已确认，无法删除"
                });
            }

            var deleted = await _mistakeClient.DeleteMistakeItemAsync(id, cancellationToken);

            return Ok(new MistakeDeleteResponse
            {
                Success = deleted.Success,
                Message = deleted.Success ? "删除成功" : "删除错题失败"
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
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
