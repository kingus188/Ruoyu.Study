using Microsoft.AspNetCore.Mvc;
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
    private readonly IHttpClientFactory _images;

    public MistakeController(
        IMistakeHttpClient mistakeClient,
        StudentAuthorizationService studentAuthorization,
        ILogger<MistakeController> logger, IHttpClientFactory images)
    {
        _mistakeClient = mistakeClient;
        _studentAuthorization = studentAuthorization;
        _logger = logger;
        _images = images;
    }

    [Microsoft.AspNetCore.Authorization.Authorize]
    [HttpGet("pending-items")]
    public async Task<IActionResult> PendingItems([FromServices] IStudentHttpClient students,
        [FromQuery] string? studentId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var account = StudentAuthorizationService.GetAccountId(User);
        if (string.IsNullOrWhiteSpace(account)) return StudentAuthorizationService.StudentForbidden();
        if (page < 1 || pageSize is < 1 or > 100 || Request.Query["studentId"].Count > 1) return BadRequest();
        StudentsByAccountResult mapping;
        try
        {
            mapping = await students.GetStudentsByIdentityAccountIdStrictAsync(account, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { return StatusCode(503, new { success = false, errorCode = "STUDENT_SCOPE_UNAVAILABLE" }); }

        var ids = mapping.Students.Select(s => s.Id).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).ToList();
        if (!string.IsNullOrEmpty(studentId))
        {
            ids.RemoveAll(id => !string.Equals(id, studentId, StringComparison.OrdinalIgnoreCase));
            if (ids.Count == 0) return StudentAuthorizationService.StudentForbidden();
        }
        try
        {
            // Each linked student contributes one consecutive segment to the combined page.
            var items = new List<MistakeItemDto>(pageSize);
            var skip = (long)(page - 1) * pageSize;
            var total = 0;
            foreach (var id in ids)
            {
                var first = await ReadPageAsync(id, 1);
                var count = first.PageMeta.TotalCount;
                total += count;
                if (skip >= count) { skip -= count; continue; }
                var localPage = (int)(skip / pageSize) + 1;
                var offset = (int)(skip % pageSize);
                skip = 0;
                while (items.Count < pageSize)
                {
                    var result = localPage == 1 ? first : await ReadPageAsync(id, localPage);
                    items.AddRange(result.Items.Skip(offset).Take(pageSize - items.Count));
                    if ((long)localPage * pageSize >= count || result.Items.Count == 0) break;
                    offset = 0;
                    localPage++;
                }
            }
            var data = items.Select(item => new
            {
                item.Id, item.StudentId, item.SourceUploadId, item.QuestionId, item.CreatedAt,
                subjectName = Mappings.SubjectToName(item.Subject), description = item.Content.Statement ?? item.RootCause,
                imageUrl = item.SourceRegions.FirstOrDefault() is { } region ? ConversationMistakeImages.Url(item, region.SourceImagePath, "medium") : null
            });
            return Ok(new { success = true, total, totalPages = (int)Math.Ceiling((double)total / pageSize), data });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (MistakeFailureException error) { return StatusCode(error.StatusCode, new { success = false, message = error.PublicMessage }); }
        catch (Exception) { _logger.LogWarning("Unable to read pending mistakes."); return StatusCode(502); }

        async Task<MistakeItemPageResult> ReadPageAsync(string id, int localPage)
        {
            var result = await _mistakeClient.GetMistakeItemListAsync(id, 0, 0, MistakeReviewStatus.PendingReview, localPage, pageSize, ct);
            if (result.Items.Any(item => !string.Equals(id, item.StudentId, StringComparison.OrdinalIgnoreCase)
                || item.ReviewStatus != MistakeReviewStatus.PendingReview))
                throw new InvalidDataException("Unexpected pending item scope.");
            return result;
        }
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
            var response = await _mistakeClient.GetMistakeItemListAsync(
                studentId, subjectVal, gradeVal, MistakeReviewStatus.LearnerVisible, page, pageSize, cancellationToken);

            var totalCount = response.PageMeta?.TotalCount ?? 0;
            var totalPages = pageSize > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 0;

            var items = response.Items.Select(item =>
            {
                var imagePaths = item.SourceRegions
                    .Select(r => r.SourceImagePath)
                    .Distinct()
                    .ToList();
                var conversation = MistakeSourceKind.IsConversation(item);

                return new MistakeItem
                {
                    Id = item.Id,
                    CreatedAt = item.CreatedAt,
                    Subject = item.Subject,
                    SubjectName = Mappings.SubjectToName(item.Subject),
                    Grade = item.Grade,
                    GradeName = Mappings.GradeToName(item.Grade),
                    ThumbnailUrl = imagePaths.Count > 0
                        ? ConversationMistakeImages.Url(item, imagePaths[0], "small")
                        : null,
                    ImageUrl = imagePaths.Count > 0
                        ? ConversationMistakeImages.Url(item, imagePaths[0], "medium")
                        : null,
                    ThumbnailUrls = imagePaths
                        .Select(p => ConversationMistakeImages.Url(item, p, "small"))
                        .ToList(),
                    Description = item.RootCause,
                    // List cards carry text only for conversation mistakes, as before the unified content.
                    QuestionText = conversation ? item.Content.Statement : null, StudentAnswer = conversation ? item.Content.StudentAnswer : null,
                    Evidence = conversation ? item.Content.Evidence : null, ReferenceAnswer = conversation ? item.Content.ReferenceAnswer : null,
                    AutomaticCollection = item.ConversationActive && item.ReviewStatus != MistakeReviewStatus.Confirmed,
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

            var imagePaths = item.SourceRegions
                .Select(r => r.SourceImagePath)
                .Distinct()
                .ToList();

            var imageUrls = imagePaths
                .Select(p => ConversationMistakeImages.Url(item, p, "medium"))
                .ToList();
            var thumbnailUrls = imagePaths
                .Select(p => ConversationMistakeImages.Url(item, p, "small"))
                .ToList();

            return Ok(new MistakeDetailResponse
            {
                Success = true,
                Data = new MistakeDetailItem
                {
                    Id = item.Id,
                    CreatedAt = item.CreatedAt,
                    Subject = item.Subject,
                    SubjectName = Mappings.SubjectToName(item.Subject),
                    Grade = item.Grade,
                    GradeName = Mappings.GradeToName(item.Grade),
                    ImageUrls = imageUrls,
                    ThumbnailUrls = thumbnailUrls,
                    Description = item.RootCause,
                    QuestionText = item.Content.Statement,
                    StudentAnswer = item.Content.StudentAnswer,
                    ReferenceAnswer = item.Content.ReferenceAnswer,
                    Explanation = item.Content.Explanation,
                    Evidence = item.Content.Evidence,
                    AutomaticCollection = item.ConversationActive && item.ReviewStatus != MistakeReviewStatus.Confirmed,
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
    public async Task<IActionResult> ConversationImage(Guid id, int index, [FromQuery] string? size,
        [FromServices] Ruoyu.Study.MistakeBff.HttpClients.Emenda.IEmendaHttpClient emenda, CancellationToken ct)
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
            var image = await ConversationMistakeImages.ReadAsync(emenda, item, index, display, ct);
            return File(image.Bytes, image.MediaType);
        }
        // Deleted tasks or retired crops answer 404 upstream; scope lookups keep their explicit status.
        catch (Ruoyu.Study.MistakeBff.HttpClients.Emenda.EmendaFailureException failure) when (failure.StatusCode is 400 or 404) { return StatusCode(failure.StatusCode); }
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
