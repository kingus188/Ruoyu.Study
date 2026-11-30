using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeUploadBff.Shared.Models;

namespace Ruoyu.Study.MistakeUploadBff.Shared;

/// <summary>
/// Upload-record management endpoints shared by the student and teacher portals.
/// The caller supplies the student ID with each upload-record request.
/// </summary>
[Route("api")]
[ApiController]
public class UploadRecordController : ControllerBase
{
    private readonly IStudentHttpClient _studentClient;
    private readonly ILogger<UploadRecordController> _logger;

    public UploadRecordController(
        IStudentHttpClient studentClient,
        ILogger<UploadRecordController> logger)
    {
        _studentClient = studentClient;
        _logger = logger;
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
        if (page < 1) page = 1;
        var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 10;
        if (pageSize <= 0) pageSize = 10;
        if (pageSize > 50) pageSize = 50;

        try
        {
            var items = new List<PendingItem>();

            var result = await _studentClient.GetUploadRecordsAsync(studentId, 0, page, pageSize, cancellationToken);

            foreach (var record in result.Items)
            {
                var statusVal = record.Status;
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

            // Student already returns only the requested page; sort within that page.
            var pagedItems = items
                .OrderBy(i => i.SortOrder)
                .ThenByDescending(i => i.CreatedAt)
                .ToList();

            var totalCount = result.TotalCount;
            var totalPages = pageSize > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 0;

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
        catch (Exception ex)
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

        if (request.Ids.Any(string.IsNullOrWhiteSpace))
        {
            return BadRequest(new { success = false, message = "Invalid upload record ID." });
        }

        try
        {
            var statuses = new Dictionary<string, string?>();
            foreach (var id in request.Ids)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // GUID spelling does not change identity; preserve each original ID in the response.
                var key = Guid.TryParse(id, out var guid) ? guid.ToString("D") : id;
                if (statuses.ContainsKey(key)) continue;
                var record = await _studentClient.GetUploadRecordStrictAsync(studentId, id, cancellationToken);
                statuses[key] = record is null ? null : Mappings.UploadStatusToString(record.Status);
            }
            cancellationToken.ThrowIfCancellationRequested();

            var results = request.Ids.Select(id =>
            {
                var key = Guid.TryParse(id, out var guid) ? guid.ToString("D") : id;
                var status = statuses[key];
                return new { id, exists = status is not null, status };
            }).ToList();

            return Ok(new { success = true, data = results });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (UploadRecordLookupException)
        {
            _logger.LogWarning("Student upload record batch lookup is unavailable.");
            return StatusCode(StatusCodes.Status502BadGateway,
                new { success = false, message = "Upload record status is unavailable." });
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
                var pendingStatuses = new HashSet<int> { 1, 2, 4 };
                var result = await _studentClient.GetUploadRecordsAsync(studentId, 0, 1, 100, cancellationToken);

                foreach (var record in result.Items)
                {
                    var statusVal = record.Status;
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
                        FailReason = null,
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
                var result = await _studentClient.GetUploadRecordsAsync(studentId, 0, page, pageSize, cancellationToken);
                totalCount = result.TotalCount;

                foreach (var record in result.Items)
                {
                    var statusStr = Mappings.UploadStatusToString(record.Status);
                    var item = new UploadRecordItem
                    {
                        Id = record.Id,
                        Status = statusStr,
                        CreatedAt = record.CreatedAt,
                        ImageCount = record.ImageEntries.Count,
                        Description = string.IsNullOrWhiteSpace(record.Comments) ? null : record.Comments,
                        ReturnReason = string.IsNullOrWhiteSpace(record.ReturnReason) ? null : record.ReturnReason,
                        FailReason = null,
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
        catch (Exception ex)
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
            var record = await _studentClient.GetUploadRecordAsync(studentId, id, cancellationToken);

            if (record == null || string.IsNullOrWhiteSpace(record.Id))
            {
                return Ok(new UploadRecordDetailResponse
                {
                    Success = false,
                    Message = "记录不存在"
                });
            }

            var statusStr = Mappings.UploadStatusToString(record.Status);
            var item = new UploadRecordItem
            {
                Id = record.Id,
                Status = statusStr,
                CreatedAt = record.CreatedAt,
                ImageCount = record.ImageEntries.Count,
                Description = string.IsNullOrWhiteSpace(record.Comments) ? null : record.Comments,
                ReturnReason = string.IsNullOrWhiteSpace(record.ReturnReason) ? null : record.ReturnReason,
                FailReason = null,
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
        catch (Exception ex)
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
            var result = await _studentClient.RemoveImageFromRecordAsync(studentId, id, imageIndex, cancellationToken);

            return Ok(new
            {
                success = result.Success,
                message = result.Message,
                recordDeleted = result.RecordDeleted,
                imageCount = result.RemainingImageCount,
            });
        }
        catch (Exception ex)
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
            var deleteResponse = await _studentClient.DeleteUploadRecordAsync(studentId, id, true, cancellationToken);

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
        catch (Exception ex)
        {
            _logger.LogError(ex, "上传记录删除失败, Id: {Id}", id);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

}
