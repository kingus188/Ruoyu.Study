using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Ruoyu.Study.Student.Contract.Protos;
using WebApi.Models;

namespace WebApi.Controllers;

[Route("api")]
[ApiController]
public class UploadRecordController : ControllerBase
{
    private readonly StudentLearningGrpcService.StudentLearningGrpcServiceClient _studentClient;
    private readonly ILogger<UploadRecordController> _logger;
    private readonly IMemoryCache _memoryCache;

    public UploadRecordController(
        StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
        ILogger<UploadRecordController> logger,
        IMemoryCache memoryCache)
    {
        _studentClient = studentClient;
        _logger = logger;
        _memoryCache = memoryCache;
    }

    [HttpGet("pending/list")]
    public async Task<IActionResult> PendingList(CancellationToken cancellationToken)
    {
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new PendingListResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        var page = int.TryParse(Request.Query["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 10;
        if (pageSize <= 0) pageSize = 10;
        if (pageSize > 50) pageSize = 50;

        try
        {
            var items = new List<PendingItem>();

            var grpcRequest = new GetUploadRecordsRequest
            {
                StudentId = studentId,
                Status = (Ruoyu.Study.Student.Contract.Protos.UploadStatus)0,
                Page = page,
                PageSize = pageSize,
            };

            var grpcResponse = await _studentClient.GetUploadRecordsAsync(grpcRequest, cancellationToken: cancellationToken);

            foreach (var record in grpcResponse.Items)
            {
                var statusVal = (int)record.Status;
                var statusStr = Mappings.UploadStatusToString(statusVal);

                var item = new PendingItem
                {
                    RecordType = "upload",
                    SortOrder = statusVal switch { 5 => 0, 4 => 1, 1 => 2, 2 => 3, _ => 4 },
                    Id = record.Id,
                    Status = statusStr,
                    CreatedAt = record.CreatedAt,
                    Comments = string.IsNullOrWhiteSpace(record.Comments) ? null : record.Comments,
                    ReturnReason = string.IsNullOrWhiteSpace(record.ReturnReason) ? null : record.ReturnReason,
                    ImageCount = record.ImageEntries.Count,
                };

                if (false) // Failed status removed
                {
                    item.FailReason = "图片处理失败，请重新上传";
                }

                if (record.ImageEntries.Count > 0)
                {
                    item.ThumbnailUrl = $"/api/image?path={Uri.EscapeDataString(record.ImageEntries[0].Path)}&size=small";
                    item.ImageUrl = $"/api/image?path={Uri.EscapeDataString(record.ImageEntries[0].Path)}&size=medium";
                    item.ThumbnailUrls = record.ImageEntries
                        .Select(p => $"/api/image?path={Uri.EscapeDataString(p.Path)}&size=small")
                        .ToList();
                    item.ImageUrls = record.ImageEntries
                        .Select(p => $"/api/image?path={Uri.EscapeDataString(p.Path)}&size=medium")
                        .ToList();
                }

                items.Add(item);
            }

            var allItems = items
                .OrderBy(i => i.SortOrder)
                .ThenByDescending(i => i.CreatedAt)
                .ToList();

            var totalCount = (int)grpcResponse.TotalCount;
            var totalPages = pageSize > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 0;
            var pagedItems = allItems.Skip((page - 1) * pageSize).Take(pageSize).ToList();

            return Ok(new PendingListResponse
            {
                Success = true,
                Total = totalCount,
                TotalPages = totalPages,
                Page = page,
                PageSize = pageSize,
                Data = pagedItems,
            });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "待处理列表查询失败, StudentId: {StudentId}", studentId);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpPost("pending/batch-status")]
    public async Task<IActionResult> BatchStatus([FromBody] BatchStatusRequest request, CancellationToken cancellationToken)
    {
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new { success = false, message = "缺少学生ID" });
        }

        if (request.Ids == null || request.Ids.Count == 0)
        {
            return Ok(new { success = true, data = Array.Empty<object>() });
        }

        try
        {
            // Fetch all upload records for this student and cross-reference requested IDs
            var grpcRequest = new GetUploadRecordsRequest
            {
                StudentId = studentId,
                Status = (Ruoyu.Study.Student.Contract.Protos.UploadStatus)0,
                Page = 1,
                PageSize = 500,
            };

            var grpcResponse = await _studentClient.GetUploadRecordsAsync(grpcRequest, cancellationToken: cancellationToken);

            var existingById = new Dictionary<string, string>();
            foreach (var record in grpcResponse.Items)
            {
                existingById[record.Id] = Mappings.UploadStatusToString((int)record.Status);
            }

            var results = request.Ids.Select(id =>
            {
                if (existingById.TryGetValue(id, out var status))
                {
                    return new { id, exists = true, status = (string?)status };
                }
                return new { id, exists = false, status = default(string?) };
            }).ToList();

            return Ok(new { success = true, data = results });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "批量状态查询失败, StudentId: {StudentId}", studentId);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpGet("upload-record/list")]
    public async Task<IActionResult> UploadRecordList(CancellationToken cancellationToken)
    {
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new UploadRecordListResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        var page = int.TryParse(Request.Query["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 10;
        if (pageSize <= 0) pageSize = 10;
        if (pageSize > 50) pageSize = 50;

        var category = Request.Query["category"].ToString();

        try
        {
            var items = new List<UploadRecordItem>();
            var totalCount = 0;

            if (category == "pending")
            {
                // 优化：单次 gRPC 调用获取全部记录，客户端过滤 pending 状态（1=Pending, 2=Processing）
                var pendingStatuses = new HashSet<int> { 1, 2, 4 };
                var grpcRequest = new GetUploadRecordsRequest
                {
                    StudentId = studentId,
                    Status = (Ruoyu.Study.Student.Contract.Protos.UploadStatus)0,
                    Page = 1,
                    PageSize = 100,
                };

                var grpcResponse = await _studentClient.GetUploadRecordsAsync(grpcRequest, cancellationToken: cancellationToken);

                foreach (var record in grpcResponse.Items)
                {
                    var statusVal = (int)record.Status;
                    if (!pendingStatuses.Contains(statusVal)) continue;

                    var statusStr = Mappings.UploadStatusToString(statusVal);
                    var item = new UploadRecordItem
                    {
                        Id = record.Id,
                        Status = statusStr,
                        CreatedAt = record.CreatedAt,
                        ImageCount = record.ImageEntries.Count,
                        Description = string.IsNullOrWhiteSpace(record.Comments) ? null : record.Comments,
                        ReturnReason = string.IsNullOrWhiteSpace(record.ReturnReason) ? null : record.ReturnReason,
                        FailReason = null, // Failed status removed
                    };

                    if (record.ImageEntries.Count > 0)
                    {
                        item.ThumbnailUrl = $"/api/image?path={Uri.EscapeDataString(record.ImageEntries[0].Path)}&size=small";
                        item.ImageUrl = $"/api/image?path={Uri.EscapeDataString(record.ImageEntries[0].Path)}&size=medium";
                        item.ThumbnailUrls = record.ImageEntries
                            .Select(p => $"/api/image?path={Uri.EscapeDataString(p.Path)}&size=small")
                            .ToList();
                        item.ImageUrls = record.ImageEntries
                            .Select(p => $"/api/image?path={Uri.EscapeDataString(p.Path)}&size=medium")
                            .ToList();
                    }

                    items.Add(item);
                }

                totalCount = items.Count;
                items = items.OrderByDescending(i => i.CreatedAt).ToList();
            }
            else
            {
                var grpcRequest = new GetUploadRecordsRequest
                {
                    StudentId = studentId,
                    Status = (Ruoyu.Study.Student.Contract.Protos.UploadStatus)0,
                    Page = page,
                    PageSize = pageSize,
                };

                var grpcResponse = await _studentClient.GetUploadRecordsAsync(grpcRequest, cancellationToken: cancellationToken);
                totalCount = (int)grpcResponse.TotalCount;

                foreach (var record in grpcResponse.Items)
                {
                    var statusStr = Mappings.UploadStatusToString((int)record.Status);
                    var item = new UploadRecordItem
                    {
                        Id = record.Id,
                        Status = statusStr,
                        CreatedAt = record.CreatedAt,
                        ImageCount = record.ImageEntries.Count,
                        Description = string.IsNullOrWhiteSpace(record.Comments) ? null : record.Comments,
                        ReturnReason = string.IsNullOrWhiteSpace(record.ReturnReason) ? null : record.ReturnReason,
                        FailReason = null, // Failed status removed
                    };

                    if (record.ImageEntries.Count > 0)
                    {
                        item.ThumbnailUrl = $"/api/image?path={Uri.EscapeDataString(record.ImageEntries[0].Path)}&size=small";
                        item.ImageUrl = $"/api/image?path={Uri.EscapeDataString(record.ImageEntries[0].Path)}&size=medium";
                        item.ThumbnailUrls = record.ImageEntries
                            .Select(p => $"/api/image?path={Uri.EscapeDataString(p.Path)}&size=small")
                            .ToList();
                        item.ImageUrls = record.ImageEntries
                            .Select(p => $"/api/image?path={Uri.EscapeDataString(p.Path)}&size=medium")
                            .ToList();
                    }

                    items.Add(item);
                }
            }

            var totalPages = pageSize > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 0;

            return Ok(new UploadRecordListResponse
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
            _logger.LogError(ex, "上传记录列表查询失败, StudentId: {StudentId}", studentId);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpGet("upload-record/{id}")]
    public async Task<IActionResult> GetUploadRecord(string id, CancellationToken cancellationToken)
    {
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new UploadRecordDetailResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        try
        {
            var grpcRequest = new GetUploadRecordRequest
            {
                RecordId = id,
                StudentId = studentId,
            };

            var record = await _studentClient.GetUploadRecordAsync(grpcRequest, cancellationToken: cancellationToken);

            if (record == null || string.IsNullOrWhiteSpace(record.Id))
            {
                return Ok(new UploadRecordDetailResponse
                {
                    Success = false,
                    Message = "记录不存在"
                });
            }

            var statusStr = Mappings.UploadStatusToString((int)record.Status);
            var item = new UploadRecordItem
            {
                Id = record.Id,
                Status = statusStr,
                CreatedAt = record.CreatedAt,
                ImageCount = record.ImageEntries.Count,
                Description = string.IsNullOrWhiteSpace(record.Comments) ? null : record.Comments,
                ReturnReason = string.IsNullOrWhiteSpace(record.ReturnReason) ? null : record.ReturnReason,
                FailReason = null, // Failed status removed
            };

            if (record.ImageEntries.Count > 0)
            {
                item.ThumbnailUrl = $"/api/image?path={Uri.EscapeDataString(record.ImageEntries[0].Path)}&size=small";
                item.ImageUrl = $"/api/image?path={Uri.EscapeDataString(record.ImageEntries[0].Path)}&size=medium";
                item.ThumbnailUrls = record.ImageEntries
                    .Select(p => $"/api/image?path={Uri.EscapeDataString(p.Path)}&size=small")
                    .ToList();
                item.ImageUrls = record.ImageEntries
                    .Select(p => $"/api/image?path={Uri.EscapeDataString(p.Path)}&size=medium")
                    .ToList();
            }

            return Ok(new UploadRecordDetailResponse
            {
                Success = true,
                Data = item,
            });
        }
        catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            return Ok(new UploadRecordDetailResponse
            {
                Success = false,
                Message = "记录不存在"
            });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "上传记录详情查询失败, Id: {Id}", id);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpDelete("upload-record/{id}/image/{imageIndex}")]
    public async Task<IActionResult> DeleteImageFromRecord(string id, int imageIndex, CancellationToken cancellationToken)
    {
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new { success = false, message = "缺少学生ID" });
        }

        try
        {
            var grpcRequest = new RemoveImageFromRecordRequest
            {
                RecordId = id,
                StudentId = studentId,
                ImageIndex = imageIndex,
            };

            var result = await _studentClient.RemoveImageFromRecordAsync(grpcRequest, cancellationToken: cancellationToken);

            return Ok(new
            {
                success = result.Success,
                message = result.Message,
                recordDeleted = result.RecordDeleted,
                imageCount = result.RemainingImageCount,
            });
        }
        catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            return Ok(new { success = false, message = "记录不存在或无权操作" });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "删除图片失败, RecordId: {Id}, ImageIndex: {Index}", id, imageIndex);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpDelete("upload-record/{id}")]
    public async Task<IActionResult> DeleteUploadRecord(string id, CancellationToken cancellationToken)
    {
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new UploadRecordDeleteResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        try
        {
            var deleteRequest = new DeleteUploadRecordRequest
            {
                RecordId = id,
                StudentId = studentId,
                DeleteOssFiles = true,
            };

            var deleteResponse = await _studentClient.DeleteUploadRecordAsync(deleteRequest, cancellationToken: cancellationToken);

            if (!deleteResponse.Success)
            {
                return Ok(new UploadRecordDeleteResponse
                {
                    Success = false,
                    Message = "记录已锁定，无法删除"
                });
            }

            return Ok(new UploadRecordDeleteResponse
            {
                Success = true,
                Message = "删除成功"
            });
        }
        catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            return Ok(new UploadRecordDeleteResponse
            {
                Success = false,
                Message = "记录不存在或无权操作"
            });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "上传记录删除失败, Id: {Id}", id);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpPost("upload-record/{id}/append-images")]
    public async Task<IActionResult> AppendImages(string id, [FromBody] AppendImagesRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            return BadRequest(new AppendImagesResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        if (request.PartIds == null || request.PartIds.Count == 0)
        {
            return BadRequest(new AppendImagesResponse
            {
                Success = false,
                Message = "请至少上传一张图片"
            });
        }

        var stagingPaths = new List<string>();

        try
        {
            foreach (var partId in request.PartIds)
            {
                if (!partId.All(c => char.IsLetterOrDigit(c)))
                {
                    return BadRequest(new AppendImagesResponse
                    {
                        Success = false,
                        Message = "无效的上传片段标识"
                    });
                }

                var stagingPath = $"uploads/staging/{partId}/upload.jpg";
                stagingPaths.Add(stagingPath);
            }

            var grpcRequest = new AppendImagesToRecordRequest
            {
                RecordId = id,
                StudentId = request.StudentId,
            };
            grpcRequest.StagingPaths.AddRange(stagingPaths);

            // Plan C: pass through the SHA-256 hashes cached during upload-part so the
            // backend can skip re-downloading the staging objects for dedup. Same
            // all-or-nothing strategy as ImageController.Upload: forward hashes only
            // when every stagingPath for this batch is still cached; any miss leaves
            // client_hashes empty and the backend falls back to hashing locally.
            var clientHashes = new List<string>(stagingPaths.Count);
            var allHashesCached = true;
            foreach (var stagingPath in stagingPaths)
            {
                if (_memoryCache.TryGetValue<string>(stagingPath, out var hashHex)
                    && !string.IsNullOrWhiteSpace(hashHex))
                {
                    clientHashes.Add(hashHex);
                }
                else
                {
                    allHashesCached = false;
                    break;
                }
            }

            if (allHashesCached)
            {
                grpcRequest.ClientHashes.AddRange(clientHashes);
            }

            var grpcResponse = await _studentClient.AppendImagesToRecordAsync(grpcRequest, cancellationToken: cancellationToken);

            var response = new AppendImagesResponse
            {
                Success = grpcResponse.Success,
                Message = grpcResponse.Success ? "追加成功" : grpcResponse.ErrorMessage,
                ImageCount = grpcResponse.Record?.ImageEntries.Count ?? 0
            };

            foreach (var dup in grpcResponse.Duplicates)
            {
                response.Duplicates.Add(new DuplicateImageInfoItem
                {
                    ImageIndex = dup.ImageIndex,
                    UploadRecordId = dup.UploadRecordId,
                    CreatedAt = dup.CreatedAt
                });
            }

            return Ok(response);
        }
        catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            return Ok(new AppendImagesResponse
            {
                Success = false,
                Message = "记录不存在或无权操作"
            });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "追加图片服务调用失败, RecordId: {Id}", id);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpPost("upload-record/{id}/resubmit")]
    public async Task<IActionResult> ResubmitUploadRecord(string id, CancellationToken cancellationToken)
    {
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new UploadRecordResubmitResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest(new UploadRecordResubmitResponse
            {
                Success = false,
                Message = "缺少记录ID"
            });
        }

        try
        {
            // 先查询记录，确认存在且状态为 Returned
            var getRequest = new GetUploadRecordRequest
            {
                RecordId = id,
                StudentId = studentId,
            };
            var record = await _studentClient.GetUploadRecordAsync(getRequest, cancellationToken: cancellationToken);

            if (record == null || string.IsNullOrWhiteSpace(record.Id))
            {
                return Ok(new UploadRecordResubmitResponse
                {
                    Success = false,
                    Message = "记录不存在或无权操作"
                });
            }

            if (record.Status != Ruoyu.Study.Student.Contract.Protos.UploadStatus.Returned)
            {
                return Ok(new UploadRecordResubmitResponse
                {
                    Success = false,
                    Message = "记录状态不允许再次提交"
                });
            }

            // 重置状态为 Pending 并重入分析队列
            var resetRequest = new ResetUploadRecordStatusRequest
            {
                RecordId = id,
                StudentId = studentId,
                TargetStatus = Ruoyu.Study.Student.Contract.Protos.UploadStatus.Pending,
            };
            var resetResponse = await _studentClient.ResetUploadRecordStatusAsync(resetRequest, cancellationToken: cancellationToken);

            if (!resetResponse.Success)
            {
                return Ok(new UploadRecordResubmitResponse
                {
                    Success = false,
                    Message = "重置状态失败，请稍后重试"
                });
            }

            return Ok(new UploadRecordResubmitResponse
            {
                Success = true,
                Message = "已重新提交，等待处理"
            });
        }
        catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            return Ok(new UploadRecordResubmitResponse
            {
                Success = false,
                Message = "记录不存在或无权操作"
            });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "再次提交失败, Id: {Id}", id);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }
}

/// <summary>
/// Request model for POST /api/pending/batch-status
/// </summary>
public class BatchStatusRequest
{
    public List<string> Ids { get; set; } = new();
}
