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

    public MistakeController(
        IMistakeHttpClient mistakeClient,
        StudentAuthorizationService studentAuthorization,
        ILogger<MistakeController> logger)
    {
        _mistakeClient = mistakeClient;
        _studentAuthorization = studentAuthorization;
        _logger = logger;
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
                studentId, subjectVal, gradeVal, MistakeReviewStatus.Confirmed, page, pageSize, cancellationToken);

            var totalCount = response.PageMeta?.TotalCount ?? 0;
            var totalPages = pageSize > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 0;

            var items = response.Items.Select(item =>
            {
                var imagePaths = item.SourceRegions
                    .Select(r => r.SourceImagePath)
                    .Distinct()
                    .ToList();

                return new MistakeItem
                {
                    Id = item.Id,
                    CreatedAt = item.CreatedAt,
                    Subject = item.Subject,
                    SubjectName = Mappings.SubjectToName(item.Subject),
                    Grade = item.Grade,
                    GradeName = Mappings.GradeToName(item.Grade),
                    ThumbnailUrl = imagePaths.Count > 0
                        ? $"/api/image?path={Uri.EscapeDataString(imagePaths[0])}&size=small"
                        : null,
                    ImageUrl = imagePaths.Count > 0
                        ? $"/api/image?path={Uri.EscapeDataString(imagePaths[0])}&size=medium"
                        : null,
                    ThumbnailUrls = imagePaths
                        .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=small")
                        .ToList(),
                    Description = item.RootCause,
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
                .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=medium")
                .ToList();
            var thumbnailUrls = imagePaths
                .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=small")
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
