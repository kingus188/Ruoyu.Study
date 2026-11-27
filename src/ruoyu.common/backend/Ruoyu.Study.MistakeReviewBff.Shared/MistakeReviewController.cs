using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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
    private readonly IHttpClientFactory _images;

    public MistakeReviewController(
        IMistakeHttpClient mistakeClient,
        IStudentHttpClient studentClient,
        ISubjectResolver subjectResolver,
        ILogger<MistakeReviewController> logger, IHttpClientFactory images)
    {
        _mistakeClient = mistakeClient;
        _studentClient = studentClient;
        _subjectResolver = subjectResolver;
        _logger = logger;
        _images = images;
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

    [HttpGet("pending-items")]
    public async Task<IActionResult> PendingItems(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var page = int.TryParse(Request.Query["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 20;
        if (pageSize <= 0) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        if (Request.Query["studentId"].Count > 1) return BadRequest();
        var studentFilter = Request.Query["studentId"].ToString();
        var subjectsParam = Request.Query["subjects"].ToString();
        List<int>? subjects = null;
        var hasSubjectFilter = !string.IsNullOrWhiteSpace(subjectsParam);
        if (hasSubjectFilter)
        {
            subjects = subjectsParam.Split(',')
                .Select(s => int.TryParse(s.Trim(), out var subj) ? subj : -1)
                .Where(s => s > 0)
                .ToList();
        }

        try
        {
            var reviewerSubjects = GetReviewerSubjects();
            if (!hasSubjectFilter && reviewerSubjects.Count == 0)
            {
                return Ok(new PendingReviewItemListResponse
                {
                    Success = true,
                    Total = 0,
                    TotalPages = 0,
                    Page = page,
                    PageSize = pageSize,
                    Data = new List<PendingReviewItemDto>(),
                });
            }

            if (subjects == null || subjects.Count == 0)
            {
                subjects = reviewerSubjects;
            }
            else
            {
                subjects = subjects.Where(s => reviewerSubjects.Contains(s)).ToList();
            }

            if (hasSubjectFilter && (subjects == null || subjects.Count == 0))
            {
                return Ok(new PendingReviewItemListResponse
                {
                    Success = true,
                    Total = 0,
                    TotalPages = 0,
                    Page = page,
                    PageSize = pageSize,
                    Data = new List<PendingReviewItemDto>(),
                });
            }

            var allUploads = new List<PendingReviewUploadDto>();
            var uploadPage = 1;
            const int uploadPageSize = 50;
            PendingReviewUploadListResult grpcResponse;

            do
            {
                grpcResponse = await _mistakeClient.GetPendingReviewUploadsAsync(
                    uploadPage, uploadPageSize, reviewerSubjects, cancellationToken);
                allUploads.AddRange(grpcResponse.Uploads);
                uploadPage++;
            } while (grpcResponse.Uploads.Count == uploadPageSize);

            allUploads = allUploads.Where(upload => reviewerSubjects.Contains(upload.Subject)).ToList();
            allUploads = await ExtractionReviewScope.FilterAsync(allUploads, User, _studentClient, cancellationToken);
            var allTotal = allUploads.Sum(upload => (int)upload.PendingCount);
            if (studentFilter.Length > 0)
                allUploads = allUploads.Where(u => string.Equals(u.StudentId, studentFilter, StringComparison.OrdinalIgnoreCase)).ToList();
            var subjectCounts = reviewerSubjects.Distinct().ToDictionary(subject => subject,
                subject => allUploads.Where(upload => upload.Subject == subject).Sum(upload => (int)upload.PendingCount));
            allUploads = allUploads.Where(upload => subjects.Contains(upload.Subject)).ToList();
            var total = allUploads.Sum(u => (int)u.PendingCount);

            if (total == 0)
            {
                return Ok(new PendingReviewItemListResponse
                {
                    Success = true,
                    Total = 0,
                    AllSubjectsTotal = allTotal,
                    SubjectCounts = subjectCounts,
                    TotalPages = 0,
                    Page = page,
                    PageSize = pageSize,
                    Data = new List<PendingReviewItemDto>(),
                });
            }

            var skipCount = (long)(Math.Max(1, page) - 1) * pageSize;

            var seenItemIds = new HashSet<string>();
            var pagedItems = new List<PendingReviewItemDto>();
            var itemsSkipped = 0;
            var itemsCollected = 0;
            var needMoreItems = true;

            foreach (var source in allUploads.GroupBy(u => u.SourceUploadId))
            {
                if (!needMoreItems) break;
                var upload = source.First();
                var sourceCount = source.Sum(summary => summary.PendingCount);

                if (itemsSkipped + sourceCount <= skipCount)
                {
                    itemsSkipped += sourceCount;
                    continue;
                }

                var itemsResponse = await _mistakeClient.GetMistakeItemsByUploadAsync(
                    upload.SourceUploadId, cancellationToken);
                ExtractionReviewScope.VerifyItems(upload, itemsResponse.Items);

                foreach (var item in itemsResponse.Items
                    .Where(i => i.ReviewStatus == MistakeReviewStatus.PendingReview
                                && subjects.Contains(i.Subject)
                                && (studentFilter.Length == 0 || string.Equals(i.StudentId, studentFilter, StringComparison.OrdinalIgnoreCase))))
                {
                    if (!seenItemIds.Add(item.Id))
                        continue;

                    if (itemsSkipped < skipCount)
                    {
                        itemsSkipped++;
                        continue;
                    }

                    if (itemsCollected < pageSize)
                    {
                        var firstRegion = item.SourceRegions.FirstOrDefault();
                        pagedItems.Add(new PendingReviewItemDto
                        {
                            Id = item.Id,
                            StudentId = item.StudentId,
                            Subject = item.Subject,
                            SubjectName = Mappings.SubjectToName(item.Subject),
                            Grade = item.Grade,
                            GradeName = Mappings.GradeToName(item.Grade),
                            SourceUploadId = item.SourceUploadId,
                            QuestionId = item.QuestionId,
                            ThumbnailUrl = firstRegion != null
                                ? ConversationMistakeImages.Url(item, firstRegion.SourceImagePath, "small")
                                : null,
                            ImageUrl = firstRegion != null
                                ? ConversationMistakeImages.Url(item, firstRegion.SourceImagePath, "medium")
                                : null,
                            ImageCount = item.SourceRegions.Count,
                            Description = item.RootCause,
                            CreatedAt = item.CreatedAt,
                        });
                        itemsCollected++;
                    }
                    else
                    {
                        needMoreItems = false;
                        break;
                    }
                }
            }

            return Ok(new PendingReviewItemListResponse
            {
                Success = true,
                Total = total,
                AllSubjectsTotal = allTotal,
                SubjectCounts = subjectCounts,
                TotalPages = pageSize > 0 ? (int)Math.Ceiling((double)total / pageSize) : 0,
                Page = page,
                PageSize = pageSize,
                Data = pagedItems,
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

    [HttpGet("pending-reviews")]
    public async Task<IActionResult> PendingReviews(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var page = int.TryParse(Request.Query["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 10;
        if (pageSize <= 0) pageSize = 10;
        if (pageSize > 50) pageSize = 50;

        var subjectsParam = Request.Query["subjects"].ToString();
        List<int>? subjects = null;
        var hasSubjectFilter = !string.IsNullOrWhiteSpace(subjectsParam);
        if (hasSubjectFilter)
        {
            subjects = subjectsParam.Split(',')
                .Select(s => int.TryParse(s.Trim(), out var subj) ? subj : -1)
                .Where(s => s > 0)
                .ToList();
        }

        try
        {
            var reviewerSubjects = GetReviewerSubjects();

            if (subjects == null || subjects.Count == 0)
            {
                subjects = reviewerSubjects;
            }
            else
            {
                subjects = subjects.Where(s => reviewerSubjects.Contains(s)).ToList();
            }

            // An empty subject list must not reach Mistake: it would mean "all subjects" there,
            // so a reviewer without assigned subjects gets an empty page, as in pending-items.
            if (subjects == null || subjects.Count == 0)
            {
                return Ok(new PendingReviewListResponse
                {
                    Success = true,
                    Total = 0,
                    TotalPages = 0,
                    Page = page,
                    PageSize = pageSize,
                    Data = new List<PendingReviewUploadItem>(),
                });
            }

            var grpcResponse = await _mistakeClient.GetPendingReviewUploadsAsync(
                page, pageSize, subjects, cancellationToken);

            var items = grpcResponse.Uploads.Select(u => new PendingReviewUploadItem
            {
                SourceUploadId = u.SourceUploadId,
                StudentId = u.StudentId,
                Subject = u.Subject,
                SubjectName = Mappings.SubjectToName(u.Subject),
                Grade = u.Grade,
                GradeName = Mappings.GradeToName(u.Grade),
                PendingCount = u.PendingCount,
                TotalCount = u.TotalCount,
                EarliestCreatedAt = u.EarliestCreatedAt,
            }).ToList();

            return Ok(new PendingReviewListResponse
            {
                Success = true,
                Total = grpcResponse.PageMeta?.TotalCount ?? 0,
                TotalPages = pageSize > 0 ? (int)Math.Ceiling((double)(grpcResponse.PageMeta?.TotalCount ?? 0) / pageSize) : 0,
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

    [HttpGet("review-detail/{sourceUploadId}")]
    public async Task<IActionResult> ReviewDetail(string sourceUploadId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var reviewerSubjects = GetReviewerSubjects();
        if (reviewerSubjects.Count == 0)
            return SubjectForbidden();

        try
        {
            var grpcResponse = await _mistakeClient.GetMistakeItemsByUploadAsync(
                sourceUploadId, cancellationToken);

            // One upload can mix subjects; only items in the reviewer's subjects are returned.
            var items = grpcResponse.Items
                .Where(item => reviewerSubjects.Contains(item.Subject))
                .Select(item => new MistakeItemReviewDetail
            {
                Id = item.Id,
                StudentId = item.StudentId,
                Subject = item.Subject,
                SubjectName = Mappings.SubjectToName(item.Subject),
                Grade = item.Grade,
                GradeName = Mappings.GradeToName(item.Grade),
                SourceUploadId = item.SourceUploadId,
                SourceRegions = item.SourceRegions.Select(r => new SourceRegionItem
                {
                    SourceImagePath = r.SourceImagePath,
                    BoundingBox = r.BoundingBox != null
                        ? new BoundingBoxItem
                        {
                            X1 = r.BoundingBox.X1,
                            Y1 = r.BoundingBox.Y1,
                            X2 = r.BoundingBox.X2,
                            Y2 = r.BoundingBox.Y2
                        }
                        : null
                }).ToList(),
                ReviewStatus = (int)item.ReviewStatus,
                ReviewStatusName = Mappings.ReviewStatusToName((int)item.ReviewStatus),
                ReviewerId = item.ReviewerId,
                ReviewedAt = item.ReviewedAt,
                RootCause = item.RootCause,
                CreatedAt = item.CreatedAt,
            }).ToList();

            return Ok(new UploadReviewDetailResponse
            {
                Success = true,
                SourceUploadId = sourceUploadId,
                Items = items,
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

    [HttpPost("review-item")]
    public async Task<IActionResult> ReviewItem([FromBody] Models.ReviewMistakeItemRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(request.Id))
            return BadRequest(new { success = false, message = "缺少错题ID" });

        if (request.ReviewStatus != 2 && request.ReviewStatus != 3)
            return BadRequest(new { success = false, message = "审核结果只能是确认(2)或退回(3)" });

        if (request.ReviewStatus == 3 && string.IsNullOrWhiteSpace(request.ReturnReason))
            return BadRequest(new { success = false, message = "退回原因不能为空" });

        var reviewerSubjects = GetReviewerSubjects();
        if (reviewerSubjects.Count == 0)
            return SubjectForbidden();

        // A requested relabel must stay within the reviewer's subjects, like add-item (IKMMZ1).
        if (request.Subject.HasValue && !reviewerSubjects.Contains(request.Subject.Value))
            return SubjectForbidden();

        // The item's current subject is always checked before the review write; the requested
        // subject alone does not grant access to an item outside the reviewer's subjects (IKMMZ1).
        try
        {
            var existingItem = await _mistakeClient.GetMistakeItemAsync(
                request.Id, cancellationToken);
            if (existingItem == null)
            {
                return NotFound(new { success = false, message = "错题不存在" });
            }
            if (!reviewerSubjects.Contains(existingItem.Subject))
                return SubjectForbidden();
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

        try
        {
            var reviewerId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                             ?? User.FindFirst("sub")?.Value
                             ?? string.Empty;

            var grpcResponse = await _mistakeClient.ReviewMistakeItemAsync(
                request.Id,
                (MistakeReviewStatus)request.ReviewStatus,
                reviewerId,
                request.RootCause ?? string.Empty,
                request.Grade ?? 0,
                request.Subject ?? 0,
                request.ReturnReason ?? string.Empty,
                cancellationToken);

            if (!grpcResponse.Success)
            {
                return Ok(new { success = false, message = grpcResponse.ErrorMessage });
            }

            return Ok(new { success = true });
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

    [HttpPost("add-item")]
    public async Task<IActionResult> AddItem([FromBody] AddMistakeItemApiRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!GetReviewerSubjects().Contains(request.Subject))
            return SubjectForbidden();

        try
        {
            var sourceRegions = request.SourceRegions.Select(region => new MistakeSourceRegionDto
            {
                SourceImagePath = region.SourceImagePath,
                BoundingBox = region.BoundingBox != null
                    ? new MistakeBoundingBoxDto
                    {
                        X1 = region.BoundingBox.X1,
                        Y1 = region.BoundingBox.Y1,
                        X2 = region.BoundingBox.X2,
                        Y2 = region.BoundingBox.Y2,
                    }
                    : null,
            }).ToList();

            var grpcResponse = await _mistakeClient.AddMistakeItemAsync(
                request.StudentId,
                request.Subject,
                request.Grade,
                request.SourceUploadId,
                request.Comments ?? string.Empty,
                sourceRegions,
                cancellationToken);

            return Ok(new { success = true, id = grpcResponse.Id });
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

            var totalCount = grpcResponse.PageMeta?.TotalCount ?? 0;
            var totalPages = pageSize > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 0;

            var items = grpcResponse.Items
                .Where(item => reviewerSubjects.Contains(item.Subject))
                .Select(item =>
            {
                var firstRegion = item.SourceRegions.FirstOrDefault();
                var thumbnailUrl = firstRegion != null
                    ? ConversationMistakeImages.Url(item, firstRegion.SourceImagePath, "small")
                    : null;
                var imageUrl = firstRegion != null
                    ? ConversationMistakeImages.Url(item, firstRegion.SourceImagePath, "medium")
                    : null;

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
                    Description = item.RootCause,
                    ThumbnailUrl = thumbnailUrl,
                    ImageUrl = imageUrl,
                    ImageCount = item.SourceRegions.Count,
                    ThumbnailUrls = item.SourceRegions
                        .Select(r => ConversationMistakeImages.Url(item, r.SourceImagePath, "small"))
                        .ToList(),
                    ImageUrls = item.SourceRegions
                        .Select(r => ConversationMistakeImages.Url(item, r.SourceImagePath, "large"))
                        .ToList(),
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

    [Microsoft.AspNetCore.Authorization.Authorize]
    [HttpGet("{id:guid}/images/{index:int}")]
    public async Task<IActionResult> ConversationImage(Guid id, int index, [FromQuery] string? size,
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
            var image = await ConversationMistakeImages.ReadAsync(emenda, item, index, display, ct);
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

            var firstRegion = grpcResponse.SourceRegions.FirstOrDefault();
            var imageUrls = grpcResponse.SourceRegions
                .Select(r => ConversationMistakeImages.Url(grpcResponse, r.SourceImagePath, "large"))
                .ToList();
            var thumbnailUrls = grpcResponse.SourceRegions
                .Select(r => ConversationMistakeImages.Url(grpcResponse, r.SourceImagePath, "small"))
                .ToList();

            var data = new
            {
                id = grpcResponse.Id,
                studentId = grpcResponse.StudentId,
                subject = grpcResponse.Subject,
                subjectName = Mappings.SubjectToName(grpcResponse.Subject),
                grade = grpcResponse.Grade,
                gradeName = Mappings.GradeToName(grpcResponse.Grade),
                rootCause = grpcResponse.RootCause,
                sourceUploadId = grpcResponse.SourceUploadId,
                reviewStatus = (int)grpcResponse.ReviewStatus,
                createdAt = grpcResponse.CreatedAt,
                imageUrl = firstRegion != null
                    ? ConversationMistakeImages.Url(grpcResponse, firstRegion.SourceImagePath, "medium")
                    : null,
                thumbnailUrl = firstRegion != null
                    ? ConversationMistakeImages.Url(grpcResponse, firstRegion.SourceImagePath, "small")
                    : null,
                imageUrls,
                thumbnailUrls,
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

    [HttpPost("{id}/return")]
    public async Task<IActionResult> ReturnMistake(string id, [FromBody] ReturnMistakeRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new { success = false, message = "缺少错题ID或学生ID" });
        }

        var reviewerSubjects = GetReviewerSubjects();
        if (reviewerSubjects.Count == 0)
            return SubjectForbidden();

        try
        {
            var mistakeItem = await _mistakeClient.GetMistakeItemAsync(id, cancellationToken);
            if (mistakeItem == null)
            {
                return Ok(new { success = false, message = "错题不存在" });
            }

            // The subject rule runs before any write; the Student mark always targets the item's
            // own student, so the required query studentId no longer chooses the student (IKMFVO).
            if (!reviewerSubjects.Contains(mistakeItem.Subject))
            {
                return SubjectForbidden();
            }

            var sourceUploadId = mistakeItem.SourceUploadId;
            if (string.IsNullOrWhiteSpace(sourceUploadId))
            {
                return BadRequest(new { success = false, message = "缺少源上传记录ID" });
            }

            var itemStudentId = mistakeItem.StudentId;
            if (string.IsNullOrWhiteSpace(itemStudentId))
            {
                return BadRequest(new { success = false, message = "缺少学生ID" });
            }

            var deleteResponse = await _mistakeClient.DeleteMistakeItemAsync(id, cancellationToken);

            if (!deleteResponse.Success)
            {
                return Ok(new { success = false, message = "删除错题失败" });
            }

            try
            {
                var comments = string.IsNullOrWhiteSpace(request.ReturnReason) ? "错题退回" : $"错题退回: {request.ReturnReason}";
                await _studentClient.MarkUploadRecordAsReturnedAsync(itemStudentId, sourceUploadId, comments, null, cancellationToken);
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
            }

            return Ok(new { success = true, message = "退回成功" });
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
