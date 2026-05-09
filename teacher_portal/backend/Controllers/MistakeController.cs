using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Mistake.Contract.Protos;
using Ruoyu.Study.Student.Contract.Protos;
using System.Security.Claims;
using TeacherWebApi.Database;
using TeacherWebApi.Models;

namespace TeacherWebApi.Controllers;

[Route("api/mistake")]
[ApiController]
public class MistakeController : ControllerBase
{
    private readonly MistakeGrpcService.MistakeGrpcServiceClient _mistakeClient;
    private readonly StudentLearningGrpcService.StudentLearningGrpcServiceClient _studentLearningClient;
    private readonly TeacherDbService _teacherDb;
    private readonly ILogger<MistakeController> _logger;

    public MistakeController(
        MistakeGrpcService.MistakeGrpcServiceClient mistakeClient,
        StudentLearningGrpcService.StudentLearningGrpcServiceClient studentLearningClient,
        TeacherDbService teacherDb,
        ILogger<MistakeController> logger)
    {
        _mistakeClient = mistakeClient;
        _studentLearningClient = studentLearningClient;
        _teacherDb = teacherDb;
        _logger = logger;
    }

    private int GetTeacherSubject()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId)) return 0;
        return _teacherDb.GetSubjectByUserId(userId);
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

        var teacherSubject = GetTeacherSubject();
        if (teacherSubject <= 0)
        {
            return BadRequest(new MistakeListResponse
            {
                Success = false,
                Message = "教师未分配科目，请联系管理员"
            });
        }

        var page = int.TryParse(Request.Query["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 10;
        if (pageSize <= 0) pageSize = 10;
        if (pageSize > 50) pageSize = 50;

        var gradeStr = Request.Query["grade"].ToString();
        var gradeVal = Mappings.NameToGrade(gradeStr);

        try
        {
            var grpcRequest = new GetMistakeListRequest
            {
                StudentId = studentId,
                Page = page,
                Size = pageSize,
                Subject = teacherSubject,
            };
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

        var teacherSubject = GetTeacherSubject();
        if (teacherSubject <= 0)
        {
            return Ok(new MistakeDetailResponse
            {
                Success = false,
                Message = "教师未分配科目，请联系管理员"
            });
        }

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

            if (grpcResponse.Mistake.Subject != teacherSubject)
            {
                return Ok(new MistakeDetailResponse
                {
                    Success = false,
                    Message = "您没有该科目的查看权限"
                });
            }

            var mistakeDetail = new MistakeDetailItem
            {
                Id = grpcResponse.Mistake.Id,
                StudentId = grpcResponse.Mistake.StudentId,
                Status = (int)grpcResponse.Mistake.Status,
                Subject = grpcResponse.Mistake.Subject,
                SubjectName = Mappings.SubjectToName(grpcResponse.Mistake.Subject),
                Grade = grpcResponse.Mistake.Grade,
                GradeName = Mappings.GradeToName(grpcResponse.Mistake.Grade),
                Type = grpcResponse.Mistake.Type,
                ErrorTypeName = Mappings.ErrorTypeToName(grpcResponse.Mistake.Type),
                CreatedAt = grpcResponse.Mistake.CreatedAt,
            };

            if (grpcResponse.Detail != null)
            {
                mistakeDetail.OriginalImages = grpcResponse.Detail.OriginalImages.ToList();
                mistakeDetail.ThumbnailUrls = grpcResponse.Detail.OriginalImages
                    .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=small")
                    .ToList();
                mistakeDetail.ImageUrls = grpcResponse.Detail.OriginalImages
                    .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=medium")
                    .ToList();
                mistakeDetail.Comments = grpcResponse.Detail.Comments;
            }

            return Ok(new MistakeDetailResponse
            {
                Success = true,
                Data = mistakeDetail
            });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "获取错题详情失败, Id: {Id}", id);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpPost("return")]
    public async Task<IActionResult> ReturnMistake([FromBody] TeacherReturnMistakeRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.MistakeId))
        {
            return BadRequest(new { success = false, message = "缺少错题ID" });
        }

        var teacherSubject = GetTeacherSubject();
        if (teacherSubject <= 0)
        {
            return BadRequest(new { success = false, message = "教师未分配科目，请联系管理员" });
        }

        try
        {
            var grpcRequest = new Ruoyu.Study.Mistake.Contract.Protos.ReturnMistakeRequest
            {
                MistakeId = request.MistakeId,
                ReturnReason = request.Comment ?? string.Empty,
            };

            var grpcResponse = await _mistakeClient.ReturnMistakeAsync(grpcRequest, cancellationToken: cancellationToken);

            if (!grpcResponse.Success)
            {
                return Ok(new { success = false, message = grpcResponse.ErrorMessage });
            }

            return Ok(new { success = true });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "退回错题失败, MistakeId: {MistakeId}", request.MistakeId);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpPost("confirm")]
    public async Task<IActionResult> ConfirmMistake([FromBody] TeacherConfirmMistakeRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.MistakeId))
        {
            return BadRequest(new { success = false, message = "缺少错题ID" });
        }

        var teacherSubject = GetTeacherSubject();
        if (teacherSubject <= 0)
        {
            return BadRequest(new { success = false, message = "教师未分配科目，请联系管理员" });
        }

        try
        {
            var grpcRequest = new MarkMistakeProcessedRequest
            {
                Id = request.MistakeId,
            };

            var grpcResponse = await _mistakeClient.MarkMistakeProcessedAsync(grpcRequest, cancellationToken: cancellationToken);

            if (!grpcResponse.Success)
            {
                return Ok(new { success = false, message = grpcResponse.ErrorMessage });
            }

            return Ok(new { success = true });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "确认错题失败, MistakeId: {MistakeId}", request.MistakeId);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    public class TeacherReturnMistakeRequest
    {
        public string? MistakeId { get; set; }
        public string? Comment { get; set; }
    }

    public class TeacherConfirmMistakeRequest
    {
        public string? MistakeId { get; set; }
    }
}
