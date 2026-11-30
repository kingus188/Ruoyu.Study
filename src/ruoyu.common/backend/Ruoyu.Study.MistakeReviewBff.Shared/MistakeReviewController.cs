using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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

    private List<int> GetReviewerSubjects() => _subjectResolver.GetSubjectIds(User);

    // Item-level endpoints deny staff who are not assigned to the item's subject (IKMFVO).
    private ObjectResult SubjectForbidden()
        => StatusCode(StatusCodes.Status403Forbidden, new
        {
            success = false,
            errorCode = "MISTAKE_SUBJECT_FORBIDDEN",
            message = "您没有该科目的查看权限",
        });

    [HttpGet("list")]
    public async Task<IActionResult> MistakeList(CancellationToken cancellationToken)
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

        var reviewerSubjects = GetReviewerSubjects();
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

        var subjectParam = Request.Query["subject"].ToString();
        int? selectedSubject = null;
        if (!string.IsNullOrWhiteSpace(subjectParam) && int.TryParse(subjectParam, out var subjectVal))
        {
            if (subjectVal > 0 && reviewerSubjects.Contains(subjectVal))
            {
                selectedSubject = subjectVal;
            }
        }

        try
        {
            var grpcResponse = await _mistakeClient.GetMistakeItemListAsync(
                studentId,
                selectedSubject ?? 0,
                0,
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
                .Where(item => reviewerSubjects.Contains(item.Subject))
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
    public async Task<IActionResult> MistakeImage(Guid id, int index, [FromQuery] string? size,
        [FromServices] Ruoyu.Study.MistakeBff.HttpClients.Emenda.IEmendaHttpClient emenda, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var display = Ruoyu.Study.MistakeBff.HttpClients.Emenda.EmendaImageSize.Normalize(size);
        if (display is null) return BadRequest();
        var subjects = GetReviewerSubjects();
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
            var image = await MistakeImages.ReadAsync(emenda, item, index, display, ct);
            return File(image.Bytes, image.MediaType);
        }
        // Deleted tasks or retired crops answer 404 upstream; scope lookups keep their explicit status.
        catch (Ruoyu.Study.MistakeBff.HttpClients.Emenda.EmendaFailureException failure) when (failure.StatusCode is 400 or 404) { return StatusCode(failure.StatusCode); }
        catch (Ruoyu.Study.PortalAuthBff.Shared.Emenda.EmendaResourceException failure) { return StatusCode(failure.StatusCode, new { success = false, errorCode = failure.ErrorCode }); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { return StatusCode(504); }
        catch (Exception) { return StatusCode(502); }
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetMistake(string id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var reviewerSubjects = GetReviewerSubjects();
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

    /// <summary>
    /// AI 重新分析根因（异步任务版）。仅教师可调用（admin_portal 不实现此端点）。
    /// 适用于 PendingReview 与 Confirmed 状态的错题；不重置 ReviewStatus。
    /// 立即返回 202 + jobId；VL 由 Mistake 服务侧 Hosted Service 异步执行。
    /// </summary>
    [HttpPost("{id}/reanalyze")]
    public async Task<IActionResult> ReanalyzeMistake(
        string id,
        [FromBody] ReanalyzeMistakeRequest? request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest(new ReanalyzeMistakeResponse { Success = false, Message = "缺少错题ID" });
        }
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new ReanalyzeMistakeResponse { Success = false, Message = "缺少学生ID" });
        }

        var reviewerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(reviewerId))
        {
            return Unauthorized(new ReanalyzeMistakeResponse { Success = false, Message = "未识别身份" });
        }

        var reviewerSubjects = GetReviewerSubjects();
        if (reviewerSubjects.Count == 0)
            return Ok(new ReanalyzeMistakeResponse { Success = false, Message = "未分配科目，无法操作" });

        // The query studentId stays required for compatibility, but the job always runs for the
        // item's own student so a caller cannot attach another student to the item (IKMFVO).
        string itemStudentId;
        try
        {
            var existingItem = await _mistakeClient.GetMistakeItemAsync(id, cancellationToken);
            if (existingItem == null)
            {
                return NotFound(new ReanalyzeMistakeResponse { Success = false, Message = "错题不存在" });
            }
            if (!reviewerSubjects.Contains(existingItem.Subject))
                return Ok(new ReanalyzeMistakeResponse { Success = false, Message = "您没有该科目的操作权限" });
            if (string.IsNullOrWhiteSpace(existingItem.StudentId))
                return BadRequest(new ReanalyzeMistakeResponse { Success = false, Message = "缺少学生ID" });
            itemStudentId = existingItem.StudentId;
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

        var teacherDescription = request?.TeacherDescription;

        try
        {
            var response = await _mistakeClient.ReanalyzeMistakeItemAsync(
                id, reviewerId, itemStudentId, teacherDescription, cancellationToken);

            if (response.Success && !string.IsNullOrEmpty(response.JobId))
            {
                Response.Headers["Location"] = $"/api/mistake/reanalyze/jobs/{response.JobId}";
                return StatusCode(StatusCodes.Status202Accepted, new StartReanalyzeJobResponse
                {
                    Success = true,
                    Data = new StartReanalyzeJobData { JobId = response.JobId }
                });
            }

            return Ok(new ReanalyzeMistakeResponse
            {
                Success = false,
                Message = response.ErrorMessage ?? "重新分析失败"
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

    /// <summary>
    /// 批量查询 Reanalyze Job 状态。最多 100 个 jobId。
    /// 返回的 Job 已被服务端按 reviewer_id 过滤，仅返回当前用户的 Job。
    /// </summary>
    [HttpGet("reanalyze/jobs")]
    public async Task<IActionResult> GetReanalyzeJobs(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var idsParam = Request.Query["ids"].ToString();
        if (string.IsNullOrWhiteSpace(idsParam))
        {
            return BadRequest(new Models.GetReanalyzeJobsResponse { Success = false, Message = "缺少 ids 参数" });
        }

        var ids = idsParam.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct()
            .ToList();
        if (ids.Count == 0)
        {
            return BadRequest(new Models.GetReanalyzeJobsResponse { Success = false, Message = "ids 数量必须在 1-100 之间" });
        }
        if (ids.Count > 100)
        {
            return BadRequest(new Models.GetReanalyzeJobsResponse { Success = false, Message = "ids 数量必须在 1-100 之间" });
        }

        var reviewerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(reviewerId))
        {
            return Unauthorized(new Models.GetReanalyzeJobsResponse { Success = false, Message = "未识别身份" });
        }

        try
        {
            var response = await _mistakeClient.GetReanalyzeJobsAsync(reviewerId, ids, cancellationToken);

            if (!response.Success)
            {
                return BadRequest(new Models.GetReanalyzeJobsResponse
                {
                    Success = false,
                    Message = response.ErrorMessage ?? "查询失败"
                });
            }

            var data = response.Jobs.Select(MapJobDto).ToList();
            return Ok(new Models.GetReanalyzeJobsResponse { Success = true, Data = data });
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

    /// <summary>
    /// 返回当前用户所有活跃（Pending / Running）Reanalyze Job。
    /// 用于页面刷新后恢复卡片角标与轮询。
    /// </summary>
    [HttpGet("reanalyze/active-jobs")]
    public async Task<IActionResult> GetActiveReanalyzeJobs(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var reviewerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(reviewerId))
        {
            return Unauthorized(new Models.GetActiveReanalyzeJobsResponse { Success = false, Message = "未识别身份" });
        }

        try
        {
            var response = await _mistakeClient.GetActiveReanalyzeJobsAsync(reviewerId, cancellationToken);

            if (!response.Success)
            {
                return BadRequest(new Models.GetActiveReanalyzeJobsResponse
                {
                    Success = false,
                    Message = response.ErrorMessage ?? "查询失败"
                });
            }

            var data = response.Jobs.Select(MapJobDto).ToList();
            return Ok(new Models.GetActiveReanalyzeJobsResponse { Success = true, Data = data });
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

    private static ReanalyzeJobStatusDto MapJobDto(ReanalyzeJobDto job) => new()
    {
        JobId = job.JobId,
        ItemId = job.ItemId,
        StudentId = job.StudentId,
        Status = job.Status.ToString(),
        NewRootCause = string.IsNullOrEmpty(job.NewRootCause) ? null : job.NewRootCause,
        ErrorMessage = string.IsNullOrEmpty(job.ErrorMessage) ? null : job.ErrorMessage,
        CreatedAt = string.IsNullOrEmpty(job.CreatedAt) ? null : job.CreatedAt,
        StartedAt = string.IsNullOrEmpty(job.StartedAt) ? null : job.StartedAt,
        CompletedAt = string.IsNullOrEmpty(job.CompletedAt) ? null : job.CompletedAt,
        VlDurationMs = job.VlDurationMs < 0 ? null : job.VlDurationMs,
    };
}
