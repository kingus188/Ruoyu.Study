using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Mistake.Contract.Protos;
using WebApi.Models;

namespace WebApi.Controllers;

[Route("api/mistake")]
[ApiController]
public class MistakeController : ControllerBase
{
    private readonly MistakeGrpcService.MistakeGrpcServiceClient _mistakeClient;
    private readonly ILogger<MistakeController> _logger;

    public MistakeController(
        MistakeGrpcService.MistakeGrpcServiceClient mistakeClient,
        ILogger<MistakeController> logger)
    {
        _mistakeClient = mistakeClient;
        _logger = logger;
    }

    [HttpGet("list")]
    public async Task<IActionResult> MistakeList(CancellationToken cancellationToken)
    {
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new MistakeListResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        var page = int.TryParse(Request.Query["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 10;
        if (pageSize <= 0) pageSize = 10;
        if (pageSize > 50) pageSize = 50;

        var subjectStr = Request.Query["subject"].ToString();
        var gradeStr = Request.Query["grade"].ToString();

        var subjectVal = Mappings.NameToSubject(subjectStr);
        var gradeVal = Mappings.NameToGrade(gradeStr);

        try
        {
            var grpcRequest = new GetMistakeItemListRequest
            {
                StudentId = studentId,
                Page = page,
                Size = pageSize,
                ReviewStatus = ReviewStatus.Confirmed,
            };
            if (subjectVal > 0) grpcRequest.Subject = subjectVal;
            if (gradeVal > 0) grpcRequest.Grade = gradeVal;

            var grpcResponse = await _mistakeClient.GetMistakeItemListAsync(grpcRequest, cancellationToken: cancellationToken);

            var totalCount = grpcResponse.PageMeta?.TotalCount ?? 0;
            var totalPages = pageSize > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 0;

            var items = grpcResponse.Items.Select(item =>
            {
                var imagePaths = item.SourceRegions
                    .Select(r => r.SourceImagePath)
                    .Distinct()
                    .ToList();

                return new MistakeItem
                {
                    Id = item.Id,
                    Status = (int)item.ReviewStatus,
                    CreatedAt = item.CreatedAt,
                    Subject = item.Subject,
                    SubjectName = Mappings.SubjectToName(item.Subject),
                    Grade = item.Grade,
                    GradeName = Mappings.GradeToName(item.Grade),
                    Type = item.Type,
                    ErrorTypeName = Mappings.ErrorTypeToName(item.Type),
                    ImageCount = imagePaths.Count,
                    ThumbnailUrl = imagePaths.Count > 0
                        ? $"/api/image?path={Uri.EscapeDataString(imagePaths[0])}&size=small"
                        : null,
                    ImageUrl = imagePaths.Count > 0
                        ? $"/api/image?path={Uri.EscapeDataString(imagePaths[0])}&size=medium"
                        : null,
                    ThumbnailUrls = imagePaths
                        .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=small")
                        .ToList(),
                    Description = item.ReviewComment,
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
        try
        {
            var grpcResponse = await _mistakeClient.GetMistakeItemAsync(new IdRequest { Id = id }, cancellationToken: cancellationToken);

            var imagePaths = grpcResponse.SourceRegions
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
                    Id = grpcResponse.Id,
                    Status = (int)grpcResponse.ReviewStatus,
                    StatusName = Mappings.ReviewStatusToName((int)grpcResponse.ReviewStatus),
                    CreatedAt = grpcResponse.CreatedAt,
                    Subject = grpcResponse.Subject,
                    SubjectName = Mappings.SubjectToName(grpcResponse.Subject),
                    Grade = grpcResponse.Grade,
                    GradeName = Mappings.GradeToName(grpcResponse.Grade),
                    Type = grpcResponse.Type,
                    ErrorTypeName = Mappings.ErrorTypeToName(grpcResponse.Type),
                    ImageUrls = imageUrls,
                    ThumbnailUrls = thumbnailUrls,
                    ImageCount = imagePaths.Count,
                    Description = grpcResponse.ReviewComment,
                }
            });
        }
        catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            return Ok(new MistakeDetailResponse
            {
                Success = false,
                Message = "错题不存在或无权操作"
            });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "错题详情查询失败, Id: {Id}", id);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteMistake(string id, CancellationToken cancellationToken)
    {
        try
        {
            var getResponse = await _mistakeClient.GetMistakeItemAsync(new IdRequest { Id = id }, cancellationToken: cancellationToken);

            if (getResponse.ReviewStatus == ReviewStatus.ReviewStatusConfirmed)
            {
                return Ok(new MistakeDeleteResponse
                {
                    Success = false,
                    Message = "该错题已确认，无法删除"
                });
            }

            await _mistakeClient.DeleteMistakeItemAsync(new IdRequest { Id = id }, cancellationToken: cancellationToken);

            return Ok(new MistakeDeleteResponse
            {
                Success = true,
                Message = "删除成功"
            });
        }
        catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            return Ok(new MistakeDeleteResponse
            {
                Success = false,
                Message = "错题不存在或无权操作"
            });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "错题删除服务调用失败, Id: {Id}", id);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }
}
