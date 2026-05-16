using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Mistake.Contract.Protos;
using Ruoyu.Study.Student.Contract.Protos;
using TeacherWebApi.Models;

namespace TeacherWebApi.Controllers;

[Route("api/upload-record")]
[ApiController]
public class UploadRecordController : ControllerBase
{
    private readonly StudentLearningGrpcService.StudentLearningGrpcServiceClient _studentLearningClient;
    private readonly MistakeGrpcService.MistakeGrpcServiceClient _mistakeClient;
    private readonly ILogger<UploadRecordController> _logger;

    public UploadRecordController(
        StudentLearningGrpcService.StudentLearningGrpcServiceClient studentLearningClient,
        MistakeGrpcService.MistakeGrpcServiceClient mistakeClient,
        ILogger<UploadRecordController> logger)
    {
        _studentLearningClient = studentLearningClient;
        _mistakeClient = mistakeClient;
        _logger = logger;
    }

    [HttpGet("pending")]
    public async Task<IActionResult> GetPendingRecords(CancellationToken cancellationToken)
    {
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return Ok(new PendingRecordListResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        var page = int.TryParse(Request.Query["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 20;
        if (pageSize <= 0) pageSize = 20;
        if (pageSize > 50) pageSize = 50;

        try
        {
            var grpcRequest = new GetUploadRecordsRequest
            {
                StudentId = studentId,
                Status = UploadStatus.Completed,
                Classification = 0,
                Page = page,
                PageSize = pageSize,
            };

            var grpcResponse = await _studentLearningClient.GetUploadRecordsAsync(grpcRequest, cancellationToken: cancellationToken);

            var items = grpcResponse.Items.Select(r => new PendingRecordItem
            {
                Id = r.Id,
                StudentId = r.StudentId,
                Status = (int)r.Status,
                StatusName = MapUploadStatus(r.Status, r.Classification),
                Classification = r.Classification,
                ImagePaths = r.ImagePaths.ToList(),
                ThumbnailUrls = r.ImagePaths.Select(p =>
                    $"/api/image?path={Uri.EscapeDataString(p)}&size=small").ToList(),
                ImageUrls = r.ImagePaths.Select(p =>
                    $"/api/image?path={Uri.EscapeDataString(p)}&size=medium").ToList(),
                ImageCount = r.ImagePaths.Count,
                Comments = r.Comments,
                CreatedAt = r.CreatedAt,
                UpdatedAt = r.UpdatedAt,
            }).ToList();

            return Ok(new PendingRecordListResponse
            {
                Success = true,
                Total = grpcResponse.TotalCount,
                TotalPages = pageSize > 0 ? (int)Math.Ceiling((double)grpcResponse.TotalCount / pageSize) : 0,
                Page = page,
                PageSize = pageSize,
                Data = items,
            });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "获取待处理记录失败, StudentId: {StudentId}", studentId);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpPost("{id}/convert-to-mistake")]
    public async Task<IActionResult> ConvertToMistake(string id, [FromBody] ConvertToMistakeRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest(new { success = false, message = "缺少记录ID" });
        }

        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            return BadRequest(new { success = false, message = "缺少学生ID" });
        }

        if (request.Subject < 1 || request.Subject > 9)
        {
            return BadRequest(new { success = false, message = "科目值无效（有效范围：1-9）" });
        }

        if (request.Grade < 1 || request.Grade > 12)
        {
            return BadRequest(new { success = false, message = "年级值无效（有效范围：1-12）" });
        }

        try
        {
            var getRecordRequest = new GetUploadRecordRequest
            {
                RecordId = id,
                StudentId = request.StudentId,
            };

            var record = await _studentLearningClient.GetUploadRecordAsync(getRecordRequest, cancellationToken: cancellationToken);

            if (record.ImagePaths.Count == 0)
            {
                return BadRequest(new { success = false, message = "该记录没有图片" });
            }

            var submitRequest = new SubmitMistakeUploadRequest
            {
                StudentId = request.StudentId,
                Subject = request.Subject,
                Grade = request.Grade,
                SourceUploadId = id,
                Comments = record.Comments,
            };
            submitRequest.ImagePaths.AddRange(record.ImagePaths);

            bool alreadySubmitted = false;
            try
            {
                var submitResponse = await _mistakeClient.SubmitMistakeUploadAsync(submitRequest, cancellationToken: cancellationToken);

                if (!submitResponse.Success)
                {
                    return Ok(new { success = false, message = submitResponse.CreatedItemIds.Count == 0 ? "转错题失败" : "部分转换失败" });
                }
            }
            catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.InvalidArgument
                && ex.Status.Detail.Contains("已提交过错题"))
            {
                alreadySubmitted = true;
                _logger.LogInformation("上传记录 {RecordId} 已提交过错题，继续标记上传记录为完成", id);
            }

            try
            {
                var markRequest = new MarkUploadRecordCompletedRequest
                {
                    RecordId = id,
                    StudentId = request.StudentId,
                    Classification = 2,
                };
                await _studentLearningClient.MarkUploadRecordCompletedAsync(markRequest, cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "转错题后标记上传记录完成失败, RecordId: {RecordId}", id);
            }

            return Ok(new ConvertToMistakeResponse
            {
                Success = true,
                Message = alreadySubmitted ? "该记录已转过错题，已重新标记为完成" : "转错题成功",
                CreatedItemCount = alreadySubmitted ? 0 : 1,
            });
        }
        catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            return NotFound(new { success = false, message = "上传记录不存在" });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "转错题失败, RecordId: {RecordId}", id);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpGet("returned")]
    public async Task<IActionResult> GetReturnedRecords(CancellationToken cancellationToken)
    {
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return Ok(new PendingRecordListResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        var page = int.TryParse(Request.Query["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 20;
        if (pageSize <= 0) pageSize = 20;
        if (pageSize > 50) pageSize = 50;

        try
        {
            var grpcRequest = new GetUploadRecordsRequest
            {
                StudentId = studentId,
                Status = UploadStatus.Returned,
                Page = page,
                PageSize = pageSize,
            };

            var grpcResponse = await _studentLearningClient.GetUploadRecordsAsync(grpcRequest, cancellationToken: cancellationToken);

            var items = grpcResponse.Items.Select(r => new PendingRecordItem
            {
                Id = r.Id,
                StudentId = r.StudentId,
                Status = (int)r.Status,
                StatusName = MapUploadStatus(r.Status, r.Classification),
                Classification = r.Classification,
                ImagePaths = r.ImagePaths.ToList(),
                ThumbnailUrls = r.ImagePaths.Select(p =>
                    $"/api/image?path={Uri.EscapeDataString(p)}&size=small").ToList(),
                ImageUrls = r.ImagePaths.Select(p =>
                    $"/api/image?path={Uri.EscapeDataString(p)}&size=medium").ToList(),
                ImageCount = r.ImagePaths.Count,
                Comments = r.Comments,
                CreatedAt = r.CreatedAt,
                UpdatedAt = r.UpdatedAt,
            }).ToList();

            return Ok(new PendingRecordListResponse
            {
                Success = true,
                Total = grpcResponse.TotalCount,
                TotalPages = pageSize > 0 ? (int)Math.Ceiling((double)grpcResponse.TotalCount / pageSize) : 0,
                Page = page,
                PageSize = pageSize,
                Data = items,
            });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "获取退回记录失败, StudentId: {StudentId}", studentId);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    private static string MapUploadStatus(UploadStatus status, int classification) => (status, classification) switch
    {
        (UploadStatus.Completed, 0) => "待分配",
        (UploadStatus.Pending, _) => "待处理",
        (UploadStatus.Processing, _) => "处理中",
        (UploadStatus.Completed, _) => "已完成",
        (UploadStatus.Failed, _) => "处理失败",
        (UploadStatus.Returned, _) => "已退回",
        _ => "未知",
    };
}
