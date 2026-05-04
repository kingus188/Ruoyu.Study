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
            var grpcRequest = new GetMistakeListRequest
            {
                StudentId = studentId,
                Page = page,
                Size = pageSize,
            };
            if (subjectVal > 0) grpcRequest.Subject = subjectVal;
            if (gradeVal > 0) grpcRequest.Grade = gradeVal;

            var grpcResponse = await _mistakeClient.GetMistakeListAsync(grpcRequest, cancellationToken: cancellationToken);

            var totalCount = grpcResponse.PageMeta?.TotalCount ?? 0;
            var totalPages = pageSize > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 0;

            var items = new List<MistakeItem>();

            var detailTasks = grpcResponse.Items.Select(async item =>
            {
                var mistakeItem = new MistakeItem
                {
                    Id = item.Id,
                    Status = (int)item.Status,
                    CreatedAt = item.CreatedAt,
                    Subject = item.Subject,
                    SubjectName = Mappings.SubjectToName(item.Subject),
                    Grade = item.Grade,
                    GradeName = Mappings.GradeToName(item.Grade),
                    Type = item.Type,
                    ErrorTypeName = Mappings.ErrorTypeToName(item.Type),
                };

                try
                {
                    var detailResponse = await _mistakeClient.GetMistakeAsync(new GetMistakeRequest
                    {
                        MistakeId = item.Id,
                        StudentId = studentId,
                    }, cancellationToken: cancellationToken);

                    var images = detailResponse.Detail?.OriginalImages ?? [];
                    mistakeItem.ImageCount = images.Count;

                    if (images.Count > 0)
                    {
                        mistakeItem.ThumbnailUrl = $"/api/image?path={Uri.EscapeDataString(images[0])}&size=small";
                        mistakeItem.ImageUrl = $"/api/image?path={Uri.EscapeDataString(images[0])}&size=medium";
                        mistakeItem.ThumbnailUrls = images
                            .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=small")
                            .ToList();
                    }

                    mistakeItem.Description = detailResponse.Detail?.Comments;
                }
                catch (RpcException ex)
                {
                    _logger.LogDebug(ex, "获取错题详情失败, Id: {Id}", item.Id);
                }

                return mistakeItem;
            }).ToList();

            var detailResults = await Task.WhenAll(detailTasks);
            items.AddRange(detailResults);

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
        var studentId = Request.Query["studentId"].ToString();

        try
        {
            var grpcRequest = new GetMistakeRequest
            {
                MistakeId = id,
            };
            if (!string.IsNullOrWhiteSpace(studentId))
            {
                grpcRequest.StudentId = studentId;
            }

            var grpcResponse = await _mistakeClient.GetMistakeAsync(grpcRequest, cancellationToken: cancellationToken);

            if (grpcResponse.Mistake == null)
            {
                return Ok(new MistakeDetailResponse
                {
                    Success = false,
                    Message = "错题不存在"
                });
            }

            var mistake = grpcResponse.Mistake;
            var detail = grpcResponse.Detail;

            var imageUrls = new List<string>();
            var thumbnailUrls = new List<string>();
            if (detail?.OriginalImages.Count > 0)
            {
                imageUrls = detail.OriginalImages
                    .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=medium")
                    .ToList();
                thumbnailUrls = detail.OriginalImages
                    .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=small")
                    .ToList();
            }

            return Ok(new MistakeDetailResponse
            {
                Success = true,
                Data = new MistakeDetailItem
                {
                    Id = mistake.Id,
                    Status = (int)mistake.Status,
                    StatusName = Mappings.StatusToName((int)mistake.Status),
                    CreatedAt = mistake.CreatedAt,
                    Subject = mistake.Subject,
                    SubjectName = Mappings.SubjectToName(mistake.Subject),
                    Grade = mistake.Grade,
                    GradeName = Mappings.GradeToName(mistake.Grade),
                    Type = mistake.Type,
                    ErrorTypeName = Mappings.ErrorTypeToName(mistake.Type),
                    ImageUrls = imageUrls,
                    ThumbnailUrls = thumbnailUrls,
                    ImageCount = imageUrls.Count,
                    Description = detail?.Comments,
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
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new MistakeDeleteResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        try
        {
            var getResponse = await _mistakeClient.GetMistakeAsync(new GetMistakeRequest
            {
                MistakeId = id,
                StudentId = studentId,
            }, cancellationToken: cancellationToken);

            if (getResponse.Mistake?.Status == MistakeStatus.Processed)
            {
                return Ok(new MistakeDeleteResponse
                {
                    Success = false,
                    Message = "该错题已归档，无法删除"
                });
            }

            await _mistakeClient.DeleteMistakeAsync(new Ruoyu.Study.Mistake.Contract.Protos.IdRequest { Id = id }, cancellationToken: cancellationToken);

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
