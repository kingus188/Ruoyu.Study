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

                    foreach (var item in itemsResponse.Items.Where(i => i.ReviewStatus == ReviewStatus.PendingReview))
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
                                Type = item.Type,
                                ErrorTypeName = Mappings.ErrorTypeToName(item.Type),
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

    [HttpPost("batch-review")]
    public async Task<IActionResult> BatchReview([FromBody] BatchReviewRequest request, CancellationToken cancellationToken)
    {
        var idsToProcess = new List<(string id, int? subject, int? grade)>();

        if (request.Items != null && request.Items.Count > 0)
        {
            idsToProcess.AddRange(request.Items.Select(item => (item.Id, item.Subject, item.Grade)));
        }
        else if (request.Ids != null && request.Ids.Count > 0)
        {
            idsToProcess.AddRange(request.Ids.Select(id => (id, (int?)null, (int?)null)));
        }

        if (idsToProcess.Count == 0)
            return BadRequest(new BatchReviewResponse { Success = false, Message = "未选择任何错题" });

        if (request.ReviewStatus != 2 && request.ReviewStatus != 3)
            return BadRequest(new BatchReviewResponse { Success = false, Message = "审核结果只能是确认(2)或驳回(3)" });

        var teacherSubjects = GetTeacherSubjects();
        if (teacherSubjects.Count == 0)
            return Ok(new BatchReviewResponse { Success = false, Message = "教师未分配科目，无法审核" });

        var reviewerId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                         ?? User.FindFirst("sub")?.Value
                         ?? string.Empty;

        var processedCount = 0;
        var failedIds = new List<string>();
        foreach (var (id, subject, grade) in idsToProcess)
        {
            // Subject permission check
            if (subject.HasValue)
            {
                if (!teacherSubjects.Contains(subject.Value))
                {
                    _logger.LogWarning("教师 {ReviewerId} 无权审核科目 {Subject} 的错题 {Id}", reviewerId, subject.Value, id);
                    failedIds.Add(id);
                    continue;
                }
            }
            else
            {
                // Subject not provided — fetch the item to check permission
                try
                {
                    var existingItem = await _mistakeClient.GetMistakeItemAsync(
                        new IdRequest { Id = id }, cancellationToken: cancellationToken);
                    if (!teacherSubjects.Contains(existingItem.Subject))
                    {
                        _logger.LogWarning("教师 {ReviewerId} 无权审核科目 {Subject} 的错题 {Id}", reviewerId, existingItem.Subject, id);
                        failedIds.Add(id);
                        continue;
                    }
                }
                catch (RpcException ex)
                {
                    _logger.LogWarning(ex, "获取错题信息失败（权限校验）, Id: {Id}", id);
                    failedIds.Add(id);
                    continue;
                }
            }

            try
            {
                var grpcRequest = new Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest
                {
                    Id = id,
                    ReviewStatus = (ReviewStatus)request.ReviewStatus,
                    ReviewerId = reviewerId,
                    ReviewComment = request.ReviewComment ?? string.Empty,
                    Grade = grade ?? 0,
                    Subject = subject ?? 0,
                };

                var grpcResponse = await _mistakeClient.ReviewMistakeItemAsync(
                    grpcRequest, cancellationToken: cancellationToken);

                if (grpcResponse.Success)
                {
                    processedCount++;

                    if (request.ReviewStatus == 3)
                    {
                        try
                        {
                            var sourceUploadId = grpcResponse.SourceUploadId;
                            var studentId = grpcResponse.StudentId;

                            await _mistakeClient.DeleteMistakeItemAsync(
                                new IdRequest { Id = id }, cancellationToken: cancellationToken);

                            if (!string.IsNullOrWhiteSpace(sourceUploadId))
                            {
                                var remainingItems = await _mistakeClient.GetMistakeItemsByUploadAsync(
                                    new GetMistakeItemsByUploadRequest { SourceUploadId = sourceUploadId },
                                    cancellationToken: cancellationToken);

                                if (remainingItems.Items.Count == 0 && !string.IsNullOrWhiteSpace(studentId))
                                {
                                    try
                                    {
                                        await _studentClient.MarkUploadRecordAsReturnedAsync(
                                            new StudentProto.MarkUploadRecordAsReturnedRequest
                                            {
                                                RecordId = sourceUploadId,
                                                StudentId = studentId,
                                                Comments = "所有错题已驳回"
                                            },
                                            cancellationToken: cancellationToken);
                                    }
                                    catch (Exception ex)
                                    {
                                        _logger.LogWarning(ex, "批量驳回后标记上传记录为已退回失败, SourceUploadId: {Id}", sourceUploadId);
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "批量驳回后清理错题记录失败, Id: {Id}", id);
                        }
                    }
                    else if (request.ReviewStatus == 2)
                    {
                        if (grpcResponse.RemovedImagePaths.Count > 0
                            && !string.IsNullOrWhiteSpace(grpcResponse.SourceUploadId)
                            && !string.IsNullOrWhiteSpace(grpcResponse.StudentId))
                        {
                            try
                            {
                                var removeReq = new StudentProto.RemoveImagesFromRecordRequest
                                {
                                    RecordId = grpcResponse.SourceUploadId,
                                    StudentId = grpcResponse.StudentId
                                };
                                removeReq.ImagePaths.AddRange(grpcResponse.RemovedImagePaths);
                                await _studentClient.RemoveImagesFromRecordAsync(removeReq, cancellationToken: cancellationToken);

                                await _studentClient.DeleteUploadRecordAfterReviewAsync(
                                    new StudentProto.DeleteUploadRecordAfterReviewRequest
                                    {
                                        RecordId = grpcResponse.SourceUploadId,
                                        StudentId = grpcResponse.StudentId
                                    },
                                    cancellationToken: cancellationToken);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogWarning(ex, "批量审核确认后清理上传记录失败, RecordId: {RecordId}", grpcResponse.SourceUploadId);
                            }
                        }
                    }
                }
                else
                {
                    failedIds.Add(id);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "批量审核单条失败, Id: {Id}", id);
                failedIds.Add(id);
            }
        }

        return Ok(new BatchReviewResponse
        {
            Success = failedIds.Count == 0,
            Message = failedIds.Count == 0
                ? $"成功审核 {processedCount} 条错题"
                : $"审核完成，{processedCount} 条成功，{failedIds.Count} 条失败",
            ProcessedCount = processedCount,
            FailedCount = failedIds.Count,
            FailedIds = failedIds,
        });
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
                ReviewComment = item.ReviewComment,
                Type = item.Type,
                ErrorTypeName = Mappings.ErrorTypeToName(item.Type),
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
            return BadRequest(new { success = false, message = "审核结果只能是确认(2)或驳回(3)" });

        var teacherSubjects = GetTeacherSubjects();
        if (teacherSubjects.Count == 0)
            return Ok(new { success = false, message = "教师未分配科目，无法审核" });

        // Subject permission check: verify the teacher has permission for the item's subject
        if (request.Subject.HasValue)
        {
            if (!teacherSubjects.Contains(request.Subject.Value))
                return Ok(new { success = false, message = "您没有该科目的审核权限" });
        }
        else
        {
            // Subject not provided in request — fetch the item to check
            try
            {
                var existingItem = await _mistakeClient.GetMistakeItemAsync(
                    new IdRequest { Id = request.Id }, cancellationToken: cancellationToken);
                if (!teacherSubjects.Contains(existingItem.Subject))
                    return Ok(new { success = false, message = "您没有该科目的审核权限" });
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
                ReviewComment = request.ReviewComment ?? string.Empty,
                Grade = request.Grade ?? 0,
                Subject = request.Subject ?? 0,
            };

            var grpcResponse = await _mistakeClient.ReviewMistakeItemAsync(
                grpcRequest,
                cancellationToken: cancellationToken);

            if (!grpcResponse.Success)
            {
                return Ok(new { success = false, message = grpcResponse.ErrorMessage });
            }

            if (request.ReviewStatus == 3)
            {
                try
                {
                    var sourceUploadId = grpcResponse.SourceUploadId;
                    var studentId = grpcResponse.StudentId;

                    await _mistakeClient.DeleteMistakeItemAsync(
                        new IdRequest { Id = request.Id }, cancellationToken: cancellationToken);

                    if (!string.IsNullOrWhiteSpace(sourceUploadId))
                    {
                        var remainingItems = await _mistakeClient.GetMistakeItemsByUploadAsync(
                            new GetMistakeItemsByUploadRequest { SourceUploadId = sourceUploadId },
                            cancellationToken: cancellationToken);

                        if (remainingItems.Items.Count == 0 && !string.IsNullOrWhiteSpace(studentId))
                        {
                            try
                            {
                                await _studentClient.MarkUploadRecordAsReturnedAsync(
                                    new StudentProto.MarkUploadRecordAsReturnedRequest
                                    {
                                        RecordId = sourceUploadId,
                                        StudentId = studentId,
                                        Comments = "所有错题已驳回"
                                    },
                                    cancellationToken: cancellationToken);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogWarning(ex, "驳回后标记上传记录为已退回失败, SourceUploadId: {Id}", sourceUploadId);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "驳回后清理错题记录失败, Id: {Id}", request.Id);
                }
            }
            else if (request.ReviewStatus == 2)
            {
                if (grpcResponse.RemovedImagePaths.Count > 0
                    && !string.IsNullOrWhiteSpace(grpcResponse.SourceUploadId)
                    && !string.IsNullOrWhiteSpace(grpcResponse.StudentId))
                {
                    try
                    {
                        var removeReq = new StudentProto.RemoveImagesFromRecordRequest
                        {
                            RecordId = grpcResponse.SourceUploadId,
                            StudentId = grpcResponse.StudentId
                        };
                        removeReq.ImagePaths.AddRange(grpcResponse.RemovedImagePaths);
                        await _studentClient.RemoveImagesFromRecordAsync(removeReq, cancellationToken: cancellationToken);

                        await _studentClient.DeleteUploadRecordAfterReviewAsync(
                            new StudentProto.DeleteUploadRecordAfterReviewRequest
                            {
                                RecordId = grpcResponse.SourceUploadId,
                                StudentId = grpcResponse.StudentId
                            },
                            cancellationToken: cancellationToken);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "审核确认后清理上传记录失败, RecordId: {RecordId}", grpcResponse.SourceUploadId);
                    }
                }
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
                Comments = request.Comments ?? string.Empty,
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

    [HttpPost("complete-review")]
    public async Task<IActionResult> CompleteReview([FromBody] CompleteReviewApiRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var grpcResponse = await _mistakeClient.CompleteUploadReviewAsync(
                new CompleteUploadReviewRequest
                {
                    SourceUploadId = request.SourceUploadId,
                    ReviewerId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                                 ?? User.FindFirst("sub")?.Value
                                 ?? string.Empty,
                },
                cancellationToken: cancellationToken);

            if (grpcResponse.Success && !string.IsNullOrWhiteSpace(grpcResponse.StudentId))
            {
                try
                {
                    if (grpcResponse.RemovedImagePaths.Count > 0)
                    {
                        var removeReq = new StudentProto.RemoveImagesFromRecordRequest
                        {
                            RecordId = request.SourceUploadId,
                            StudentId = grpcResponse.StudentId
                        };
                        removeReq.ImagePaths.AddRange(grpcResponse.RemovedImagePaths);
                        await _studentClient.RemoveImagesFromRecordAsync(removeReq, cancellationToken: cancellationToken);
                    }

                    await _studentClient.DeleteUploadRecordAfterReviewAsync(
                        new StudentProto.DeleteUploadRecordAfterReviewRequest
                        {
                            RecordId = request.SourceUploadId,
                            StudentId = grpcResponse.StudentId
                        },
                        cancellationToken: cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "审核完成后清理上传记录失败, RecordId: {RecordId}", request.SourceUploadId);
                }
            }

            return Ok(new { success = grpcResponse.Success, message = grpcResponse.ErrorMessage });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "完成审核失败, SourceUploadId: {Id}", request.SourceUploadId);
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
        var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 10;
        if (pageSize <= 0) pageSize = 10;
        if (pageSize > 50) pageSize = 50;

        // 解析科目参数，支持多个科目
        var subjectParam = Request.Query["subject"].ToString();
        List<int>? selectedSubjects = null;
        if (!string.IsNullOrWhiteSpace(subjectParam))
        {
            selectedSubjects = subjectParam.Split(',')
                .Select(s => int.TryParse(s.Trim(), out var sp) ? sp : -1)
                .Where(s => s > 0 && teacherSubjects.Contains(s))
                .ToList();
        }

        try
        {
            var grpcRequest = new GetMistakeItemListRequest
            {
                StudentId = studentId,
                Page = page,
                Size = pageSize,
                Subject = -1, // 不在这里过滤，等下在内存中过滤，或者后续可以更新 grpc 接口支持多科目
                ReviewStatus = ReviewStatus.Confirmed,
            };

            var grpcResponse = await _mistakeClient.GetMistakeItemListAsync(grpcRequest, cancellationToken: cancellationToken);

            var items = grpcResponse.Items
                .Where(item => teacherSubjects.Contains(item.Subject))
                .Where(item => 
                {
                    // 如果有选中的科目，只返回选中科目的错题
                    if (selectedSubjects != null && selectedSubjects.Count > 0)
                    {
                        return selectedSubjects.Contains(item.Subject);
                    }
                    return true;
                })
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
                    Type = item.Type,
                    ErrorTypeName = Mappings.ErrorTypeToName(item.Type),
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
                Total = items.Count, // 由于我们在内存中过滤，总数应该是过滤后的数量
                TotalPages = pageSize > 0 ? (int)Math.Ceiling((double)items.Count / pageSize) : 0,
                Page = page,
                PageSize = pageSize,
                Data = items.Skip((page - 1) * pageSize).Take(pageSize).ToList(), // 分页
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
        try
        {
            var grpcResponse = await _mistakeClient.GetMistakeItemAsync(
                new IdRequest { Id = id },
                cancellationToken: cancellationToken);

            var detail = new MistakeItemReviewDetail
            {
                Id = grpcResponse.Id,
                StudentId = grpcResponse.StudentId,
                Subject = grpcResponse.Subject,
                SubjectName = Mappings.SubjectToName(grpcResponse.Subject),
                Grade = grpcResponse.Grade,
                GradeName = Mappings.GradeToName(grpcResponse.Grade),
                SourceUploadId = grpcResponse.SourceUploadId,
                SourceRegions = grpcResponse.SourceRegions.Select(r => new SourceRegionItem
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
                ReviewStatus = (int)grpcResponse.ReviewStatus,
                ReviewStatusName = Mappings.ReviewStatusToName((int)grpcResponse.ReviewStatus),
                ReviewerId = grpcResponse.ReviewerId,
                ReviewedAt = grpcResponse.ReviewedAt,
                ReviewComment = grpcResponse.ReviewComment,
                Type = grpcResponse.Type,
                ErrorTypeName = Mappings.ErrorTypeToName(grpcResponse.Type),
                CreatedAt = grpcResponse.CreatedAt,
            };

            return Ok(new UploadReviewDetailResponse
            {
                Success = true,
                SourceUploadId = grpcResponse.SourceUploadId,
                Items = new List<MistakeItemReviewDetail> { detail },
            });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "获取错题详情失败, Id: {Id}", id);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }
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

public class CompleteReviewApiRequest
{
    public string SourceUploadId { get; set; } = string.Empty;
}

public class ReturnMistakeRequest
{
    public string ReturnReason { get; set; } = string.Empty;
}
