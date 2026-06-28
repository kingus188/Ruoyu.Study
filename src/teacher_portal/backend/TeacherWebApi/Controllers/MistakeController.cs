using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Mistake.Contract.Protos;
using StudentProto = Ruoyu.Study.Student.Contract.Protos;
using System.Security.Claims;
using TeacherWebApi.Database;
using TeacherWebApi.Models;

namespace TeacherWebApi.Controllers;

[Route("api/mistake")]
[ApiController]
public class MistakeController : ControllerBase
{
    private readonly MistakeGrpcService.MistakeGrpcServiceClient _mistakeClient;
    private readonly StudentProto.StudentLearningGrpcService.StudentLearningGrpcServiceClient _studentClient;
    private readonly TeacherDbService _teacherDb;
    private readonly ILogger<MistakeController> _logger;

    public MistakeController(
        MistakeGrpcService.MistakeGrpcServiceClient mistakeClient,
        StudentProto.StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
        TeacherDbService teacherDb,
        ILogger<MistakeController> logger)
    {
        _mistakeClient = mistakeClient;
        _studentClient = studentClient;
        _teacherDb = teacherDb;
        _logger = logger;
    }

    private List<int> GetTeacherSubjects()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId)) return new List<int>();
        return _teacherDb.GetSubjectsByUserId(userId) ?? new List<int>();
    }

    [HttpGet("pending-items")]
    public async Task<IActionResult> PendingItems(CancellationToken cancellationToken)
    {
        var page = int.TryParse(Request.Query["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 20;
        if (pageSize <= 0) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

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
            var teacherSubjects = GetTeacherSubjects();
            if (!hasSubjectFilter && teacherSubjects.Count == 0)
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
                subjects = teacherSubjects;
            }
            else
            {
                subjects = subjects.Where(s => teacherSubjects.Contains(s)).ToList();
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

            // Fetch all uploads with pagination to calculate total from PendingCount
            var allUploads = new List<PendingReviewUploadDto>();
            var uploadPage = 1;
            const int uploadPageSize = 50;
            PendingReviewUploadListResponse grpcResponse;

            do
            {
                var uploadRequest = new GetPendingReviewUploadsRequest { Page = uploadPage, Size = uploadPageSize };
                if (subjects != null && subjects.Count > 0)
                {
                    uploadRequest.Subjects.AddRange(subjects);
                }

                grpcResponse = await _mistakeClient.GetPendingReviewUploadsAsync(
                    uploadRequest, cancellationToken: cancellationToken);
                allUploads.AddRange(grpcResponse.Uploads);
                uploadPage++;
            } while (grpcResponse.Uploads.Count == uploadPageSize);

            // Calculate total from PendingCount — avoids fetching all items just to count them
            var total = allUploads.Sum(u => (int)u.PendingCount);

            if (total == 0)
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

            // Server-side pagination: skip uploads whose items fall entirely before the current page,
            // and only fetch items for uploads that overlap with the requested page range
            var skipCount = (page - 1) * pageSize;
            var seenUploadIds = new HashSet<string>();
            var seenItemIds = new HashSet<string>();
            var pagedItems = new List<PendingReviewItemDto>();
            var itemsSkipped = 0;
            var itemsCollected = 0;
            var needMoreItems = true;

            foreach (var upload in allUploads)
            {
                if (!needMoreItems) break;
                if (!seenUploadIds.Add(upload.SourceUploadId))
                    continue;

                // If all items in this upload are before our page, skip entirely (no gRPC call needed)
                if (itemsSkipped + upload.PendingCount <= skipCount)
                {
                    itemsSkipped += (int)upload.PendingCount;
                    continue;
                }

                try
                {
                    var itemsResponse = await _mistakeClient.GetMistakeItemsByUploadAsync(
                        new GetMistakeItemsByUploadRequest { SourceUploadId = upload.SourceUploadId },
                        cancellationToken: cancellationToken);

                    // 2026-06-27: GetMistakeItemsByUploadAsync returns ALL items under an upload
                    // (regardless of subject). When the upload contains mixed subjects, the
                    // upstream PendingCount has already been split by subject, but here we must
                    // re-apply the subject filter — otherwise items of other subjects leak into
                    // the page (mismatching `total` and producing extra cards).
                    foreach (var item in itemsResponse.Items
                        .Where(i => i.ReviewStatus == ReviewStatus.PendingReview
                                    && subjects.Contains(i.Subject)))
                    {
                        if (!seenItemIds.Add(item.Id))
                            continue;

                        // Skip items before the current page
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
                                ThumbnailUrl = firstRegion != null
                                    ? $"/api/image?path={Uri.EscapeDataString(firstRegion.SourceImagePath)}&size=small"
                                    : null,
                                ImageUrl = firstRegion != null
                                    ? $"/api/image?path={Uri.EscapeDataString(firstRegion.SourceImagePath)}&size=medium"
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
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "获取上传记录 {Id} 的错题条目失败", upload.SourceUploadId);
                }
            }

            return Ok(new PendingReviewItemListResponse
            {
                Success = true,
                Total = total,
                TotalPages = pageSize > 0 ? (int)Math.Ceiling((double)total / pageSize) : 0,
                Page = page,
                PageSize = pageSize,
                Data = pagedItems,
            });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "获取待审核错题条目列表失败");
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpGet("pending-reviews")]
    public async Task<IActionResult> PendingReviews(CancellationToken cancellationToken)
    {
        var page = int.TryParse(Request.Query["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 10;
        if (pageSize <= 0) pageSize = 10;
        if (pageSize > 50) pageSize = 50;

        // 解析科目参数，支持多个科目逗号分隔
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
            var request = new GetPendingReviewUploadsRequest { Page = page, Size = pageSize };
            var teacherSubjects = GetTeacherSubjects();
            
            // 如果没有指定科目参数，使用教师的所有科目进行过滤
            if (subjects == null || subjects.Count == 0)
            {
                subjects = teacherSubjects;
            }
            else
            {
                // 确保只使用教师有权限的科目
                subjects = subjects.Where(s => teacherSubjects.Contains(s)).ToList();
            }

            // 如果用户指定了科目但过滤后为空（请求了无权限的科目），返回空结果
            if (hasSubjectFilter && (subjects == null || subjects.Count == 0))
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

            if (subjects != null && subjects.Count > 0)
            {
                request.Subjects.AddRange(subjects);
            }

            var grpcResponse = await _mistakeClient.GetPendingReviewUploadsAsync(
                request,
                cancellationToken: cancellationToken);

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
        catch (RpcException ex)
        {
            _logger.LogError(ex, "获取待审核列表失败");
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpGet("review-detail/{sourceUploadId}")]
    public async Task<IActionResult> ReviewDetail(string sourceUploadId, CancellationToken cancellationToken)
    {
        try
        {
            var grpcResponse = await _mistakeClient.GetMistakeItemsByUploadAsync(
                new GetMistakeItemsByUploadRequest { SourceUploadId = sourceUploadId },
                cancellationToken: cancellationToken);

            var items = grpcResponse.Items.Select(item => new MistakeItemReviewDetail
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
        catch (RpcException ex)
        {
            _logger.LogError(ex, "获取审核详情失败, SourceUploadId: {Id}", sourceUploadId);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpPost("review-item")]
    public async Task<IActionResult> ReviewItem([FromBody] Models.ReviewMistakeItemRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            return BadRequest(new { success = false, message = "缺少错题ID" });

        if (request.ReviewStatus != 2 && request.ReviewStatus != 3)
            return BadRequest(new { success = false, message = "审核结果只能是确认(2)或退回(3)" });

        // FR-05: Return reason is required when rejecting (ReviewStatus == 3).
        if (request.ReviewStatus == 3 && string.IsNullOrWhiteSpace(request.ReturnReason))
            return BadRequest(new { success = false, message = "退回原因不能为空" });

        var teacherSubjects = GetTeacherSubjects();
        if (teacherSubjects.Count == 0)
            return Ok(new { success = false, message = "教师未分配科目，无法审核" });

        // Subject permission check
        if (request.Subject.HasValue)
        {
            if (!teacherSubjects.Contains(request.Subject.Value))
                return Ok(new { success = false, message = "您没有该科目的审核权限" });
        }
        else
        {
            try
            {
                var existingItem = await _mistakeClient.GetMistakeItemAsync(
                    new IdRequest { Id = request.Id }, cancellationToken: cancellationToken);
                if (!teacherSubjects.Contains(existingItem.Subject))
                    return Ok(new { success = false, message = "您没有该科目的审核权限" });
            }
            catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
            {
                return NotFound(new { success = false, message = "错题不存在" });
            }
            catch (RpcException ex)
            {
                _logger.LogError(ex, "获取错题信息失败（权限校验）, Id: {Id}", request.Id);
                return StatusCode(StatusCodes.Status502BadGateway);
            }
        }

        try
        {
            var grpcRequest = new Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest
            {
                Id = request.Id,
                ReviewStatus = (ReviewStatus)request.ReviewStatus,
                ReviewerId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                             ?? User.FindFirst("sub")?.Value
                             ?? string.Empty,
                RootCause = request.RootCause ?? string.Empty,
                Grade = request.Grade ?? 0,
                Subject = request.Subject ?? 0,
                ReturnReason = request.ReturnReason ?? string.Empty,
            };

            var grpcResponse = await _mistakeClient.ReviewMistakeItemAsync(
                grpcRequest,
                cancellationToken: cancellationToken);

            if (!grpcResponse.Success)
            {
                return Ok(new { success = false, message = grpcResponse.ErrorMessage });
            }

            return Ok(new { success = true });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "审核错题失败, Id: {Id}", request.Id);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpPost("add-item")]
    public async Task<IActionResult> AddItem([FromBody] AddMistakeItemApiRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var grpcRequest = new AddMistakeItemRequest
            {
                StudentId = request.StudentId,
                Subject = request.Subject,
                Grade = request.Grade,
                SourceUploadId = request.SourceUploadId,
                RootCause = request.Comments ?? string.Empty,
            };

            foreach (var region in request.SourceRegions)
            {
                var regionProto = new Ruoyu.Study.Mistake.Contract.Protos.SourceRegion
                {
                    SourceImagePath = region.SourceImagePath,
                };
                if (region.BoundingBox != null)
                {
                    regionProto.BoundingBox = new Ruoyu.Study.Mistake.Contract.Protos.BoundingBox
                    {
                        X1 = region.BoundingBox.X1,
                        Y1 = region.BoundingBox.Y1,
                        X2 = region.BoundingBox.X2,
                        Y2 = region.BoundingBox.Y2,
                    };
                }
                grpcRequest.SourceRegions.Add(regionProto);
            }

            var grpcResponse = await _mistakeClient.AddMistakeItemAsync(grpcRequest, cancellationToken: cancellationToken);

            return Ok(new { success = true, id = grpcResponse.Id });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "添加错题条目失败");
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpGet("list")]
    public async Task<IActionResult> MistakeList(CancellationToken cancellationToken)
    {
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return Ok(new MistakeListResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        var teacherSubjects = GetTeacherSubjects();
        if (teacherSubjects.Count == 0)
        {
            return Ok(new MistakeListResponse
            {
                Success = false,
                Message = "教师未分配科目，请联系管理员"
            });
        }

        var page = int.TryParse(Request.Query["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 20;
        if (pageSize <= 0) pageSize = 20;
        if (pageSize > 50) pageSize = 50;

        // 解析科目参数，单选
        var subjectParam = Request.Query["subject"].ToString();
        int? selectedSubject = null;
        if (!string.IsNullOrWhiteSpace(subjectParam) && int.TryParse(subjectParam, out var subjectVal))
        {
            if (subjectVal > 0 && teacherSubjects.Contains(subjectVal))
            {
                selectedSubject = subjectVal;
            }
        }

        try
        {
            var grpcRequest = new GetMistakeItemListRequest
            {
                StudentId = studentId,
                Page = page,
                Size = pageSize,
                ReviewStatus = ReviewStatus.Confirmed,
            };

            // 如果指定了科目，使用指定科目；否则不设置 Subject（gRPC 默认 0 = 不过滤科目），
            // 由 Mistake Service 返回全部科目的错题，再由下方 teacherSubjects.Contains 过滤教师授权范围。
            if (selectedSubject.HasValue)
            {
                grpcRequest.Subject = selectedSubject.Value;
            }

            var grpcResponse = await _mistakeClient.GetMistakeItemListAsync(grpcRequest, cancellationToken: cancellationToken);

            var totalCount = grpcResponse.PageMeta?.TotalCount ?? 0;
            var totalPages = pageSize > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 0;

            var items = grpcResponse.Items
                .Where(item => teacherSubjects.Contains(item.Subject))
                .Select(item =>
            {
                var firstRegion = item.SourceRegions.FirstOrDefault();
                var thumbnailUrl = firstRegion != null
                    ? $"/api/image?path={Uri.EscapeDataString(firstRegion.SourceImagePath)}&size=small"
                    : null;
                var imageUrl = firstRegion != null
                    ? $"/api/image?path={Uri.EscapeDataString(firstRegion.SourceImagePath)}&size=medium"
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
                        .Select(r => $"/api/image?path={Uri.EscapeDataString(r.SourceImagePath)}&size=small")
                        .ToList(),
                    ImageUrls = item.SourceRegions
                        .Select(r => $"/api/image?path={Uri.EscapeDataString(r.SourceImagePath)}&size=large")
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
        catch (RpcException ex)
        {
            _logger.LogError(ex, "错题列表查询失败, StudentId: {StudentId}", studentId);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetMistake(string id, CancellationToken cancellationToken)
    {
        _logger.LogInformation("GetMistake called with Id: {Id}", id);
        try
        {
            var grpcResponse = await _mistakeClient.GetMistakeItemAsync(
                new IdRequest { Id = id },
                cancellationToken: cancellationToken);

            var firstRegion = grpcResponse.SourceRegions.FirstOrDefault();
            var imageUrls = grpcResponse.SourceRegions
                .Select(r => $"/api/image?path={Uri.EscapeDataString(r.SourceImagePath)}&size=large")
                .ToList();
            var thumbnailUrls = grpcResponse.SourceRegions
                .Select(r => $"/api/image?path={Uri.EscapeDataString(r.SourceImagePath)}&size=small")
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
                    ? $"/api/image?path={Uri.EscapeDataString(firstRegion.SourceImagePath)}&size=medium"
                    : null,
                thumbnailUrl = firstRegion != null
                    ? $"/api/image?path={Uri.EscapeDataString(firstRegion.SourceImagePath)}&size=small"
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
        catch (RpcException ex)
        {
            _logger.LogError(ex, "获取错题详情失败 (gRPC), Id: {Id}, StatusCode: {StatusCode}", id, ex.StatusCode);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "获取错题详情失败, Id: {Id}", id);
            return StatusCode(StatusCodes.Status500InternalServerError);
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
            return Unauthorized(new ReanalyzeMistakeResponse { Success = false, Message = "未识别教师身份" });
        }

        // Subject permission check — same pattern as ReviewItem
        var teacherSubjects = GetTeacherSubjects();
        if (teacherSubjects.Count == 0)
            return Ok(new ReanalyzeMistakeResponse { Success = false, Message = "教师未分配科目，无法操作" });

        try
        {
            var existingItem = await _mistakeClient.GetMistakeItemAsync(
                new IdRequest { Id = id }, cancellationToken: cancellationToken);
            if (!teacherSubjects.Contains(existingItem.Subject))
                return Ok(new ReanalyzeMistakeResponse { Success = false, Message = "您没有该科目的操作权限" });
        }
        catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            return NotFound(new ReanalyzeMistakeResponse { Success = false, Message = "错题不存在" });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "获取错题信息失败（权限校验）, Id: {Id}", id);
            return StatusCode(StatusCodes.Status502BadGateway);
        }

        var teacherDescription = request?.TeacherDescription;

        try
        {
            var grpcRequest = new ReanalyzeMistakeItemRequest
            {
                Id = id,
                ReviewerId = reviewerId,
                StudentId = studentId,
                TeacherDescription = teacherDescription ?? string.Empty
            };
            var response = await _mistakeClient.ReanalyzeMistakeItemAsync(grpcRequest, cancellationToken: cancellationToken);

            if (response.Success && !string.IsNullOrEmpty(response.JobId))
            {
                _logger.LogInformation(
                    "ReanalyzeMistake accepted: id={ItemId}, jobId={JobId}, reviewerId={ReviewerId}",
                    id, response.JobId, reviewerId);
                Response.Headers["Location"] = $"/api/mistake/reanalyze/jobs/{response.JobId}";
                return StatusCode(StatusCodes.Status202Accepted, new StartReanalyzeJobResponse
                {
                    Success = true,
                    Data = new StartReanalyzeJobData { JobId = response.JobId }
                });
            }

            _logger.LogWarning(
                "ReanalyzeMistake failed: id={ItemId}, message={Message}",
                id, response.ErrorMessage);
            return Ok(new ReanalyzeMistakeResponse
            {
                Success = false,
                Message = response.ErrorMessage ?? "重新分析失败"
            });
        }
        catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            return NotFound(new ReanalyzeMistakeResponse { Success = false, Message = ex.Status.Detail });
        }
        catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.InvalidArgument)
        {
            return BadRequest(new ReanalyzeMistakeResponse { Success = false, Message = ex.Status.Detail });
        }
        catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.FailedPrecondition)
        {
            return UnprocessableEntity(new ReanalyzeMistakeResponse { Success = false, Message = ex.Status.Detail });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "ReanalyzeMistake gRPC error: id={Id}", id);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    /// <summary>
    /// 批量查询 Reanalyze Job 状态。最多 100 个 jobId。
    /// 返回的 Job 已被服务端按 reviewer_id 过滤，仅返回当前教师的 Job。
    /// </summary>
    [HttpGet("reanalyze/jobs")]
    public async Task<IActionResult> GetReanalyzeJobs(CancellationToken cancellationToken)
    {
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
            return Unauthorized(new Models.GetReanalyzeJobsResponse { Success = false, Message = "未识别教师身份" });
        }

        try
        {
            var grpcRequest = new GetReanalyzeJobsRequest { ReviewerId = reviewerId };
            grpcRequest.JobIds.AddRange(ids);
            var response = await _mistakeClient.GetReanalyzeJobsAsync(grpcRequest, cancellationToken: cancellationToken);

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
        catch (RpcException ex)
        {
            _logger.LogError(ex, "GetReanalyzeJobs gRPC error");
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    /// <summary>
    /// 返回当前教师所有活跃（Pending / Running）Reanalyze Job。
    /// 用于页面刷新后恢复卡片角标与轮询。
    /// </summary>
    [HttpGet("reanalyze/active-jobs")]
    public async Task<IActionResult> GetActiveReanalyzeJobs(CancellationToken cancellationToken)
    {
        var reviewerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(reviewerId))
        {
            return Unauthorized(new Models.GetActiveReanalyzeJobsResponse { Success = false, Message = "未识别教师身份" });
        }

        try
        {
            var response = await _mistakeClient.GetActiveReanalyzeJobsAsync(
                new GetActiveReanalyzeJobsRequest { ReviewerId = reviewerId },
                cancellationToken: cancellationToken);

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
        catch (RpcException ex)
        {
            _logger.LogError(ex, "GetActiveReanalyzeJobs gRPC error");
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
        // gRPC uses -1 to mean "not measured" (Pending/Running or Failed early).
        VlDurationMs = job.VlDurationMs < 0 ? null : job.VlDurationMs,
    };

    [HttpPost("{id}/return")]
    public async Task<IActionResult> ReturnMistake(string id, [FromBody] ReturnMistakeRequest request, CancellationToken cancellationToken)
    {
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new { success = false, message = "缺少错题ID或学生ID" });
        }

        try
        {
            var mistakeItem = await _mistakeClient.GetMistakeItemAsync(
                new IdRequest { Id = id }, cancellationToken: cancellationToken);

            var sourceUploadId = mistakeItem.SourceUploadId;
            if (string.IsNullOrWhiteSpace(sourceUploadId))
            {
                return BadRequest(new { success = false, message = "缺少源上传记录ID" });
            }

            var deleteResponse = await _mistakeClient.DeleteMistakeItemAsync(
                new IdRequest { Id = id }, cancellationToken: cancellationToken);

            if (!deleteResponse.Success)
            {
                return Ok(new { success = false, message = "删除错题失败" });
            }

            try
            {
                var returnRequest = new StudentProto.MarkUploadRecordAsReturnedRequest
                {
                    RecordId = sourceUploadId,
                    StudentId = studentId,
                    Comments = string.IsNullOrWhiteSpace(request.ReturnReason) ? "错题退回" : $"错题退回: {request.ReturnReason}",
                };

                await _studentClient.MarkUploadRecordAsReturnedAsync(returnRequest, cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "退回错题后更新上传记录状态失败, MistakeId: {Id}, SourceUploadId: {SourceUploadId}", id, sourceUploadId);
            }

            return Ok(new { success = true, message = "退回成功" });
        }
        catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            return Ok(new { success = false, message = "错题不存在" });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "退回错题失败, Id: {Id}", id);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }
}

public class ReturnMistakeRequest
{
    public string ReturnReason { get; set; } = string.Empty;
}
