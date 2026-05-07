using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Mistake.Contract.Protos;
using Ruoyu.Study.Student.Contract.Protos;

namespace TeacherWebApi.Controllers;

[Route("api/mistake")]
[ApiController]
public class MistakeController : ControllerBase
{
    private readonly MistakeGrpcService.MistakeGrpcServiceClient _mistakeClient;
    private readonly StudentLearningGrpcService.StudentLearningGrpcServiceClient _studentLearningClient;
    private readonly ILogger<MistakeController> _logger;

    public MistakeController(
        MistakeGrpcService.MistakeGrpcServiceClient mistakeClient,
        StudentLearningGrpcService.StudentLearningGrpcServiceClient studentLearningClient,
        ILogger<MistakeController> logger)
    {
        _mistakeClient = mistakeClient;
        _studentLearningClient = studentLearningClient;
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

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateMistake(string id, [FromBody] UpdateMistakeRequestDto request, CancellationToken cancellationToken)
    {
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new MistakeEditResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        try
        {
            var grpcRequest = new Ruoyu.Study.Mistake.Contract.Protos.UpdateMistakeRequest
            {
                MistakeId = id,
                Comments = request.Description ?? "",
            };
            if (request.Subject > 0) grpcRequest.Subject = request.Subject;
            if (request.Grade > 0) grpcRequest.Grade = request.Grade;
            if (request.Type > 0) grpcRequest.Type = request.Type;

            var grpcResponse = await _mistakeClient.UpdateMistakeAsync(grpcRequest, cancellationToken: cancellationToken);

            return Ok(new MistakeEditResponse
            {
                Success = grpcResponse.Success,
                Message = grpcResponse.Success ? "更新成功" : "更新失败"
            });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "错题编辑服务调用失败, Id: {Id}", id);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpPost("{id}/return")]
    public async Task<IActionResult> ReturnMistake(string id, [FromBody] ReturnMistakeRequestDto request, CancellationToken cancellationToken)
    {
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new MistakeEditResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        try
        {
            var getMistakeResponse = await _mistakeClient.GetMistakeAsync(new GetMistakeRequest
            {
                MistakeId = id,
                StudentId = studentId,
            }, cancellationToken: cancellationToken);

            if (getMistakeResponse.Mistake == null)
            {
                return Ok(new MistakeEditResponse
                {
                    Success = false,
                    Message = "错题不存在"
                });
            }

            var imagePaths = getMistakeResponse.Detail?.OriginalImages ?? [];

            var createReturnedRequest = new CreateReturnedRecordRequest
            {
                StudentId = studentId,
                Comments = request.ReturnReason ?? ""
            };
            createReturnedRequest.ImagePaths.AddRange(imagePaths);

            try
            {
                var studentResult = await _studentLearningClient.CreateReturnedRecordAsync(createReturnedRequest, cancellationToken: cancellationToken);

                if (!studentResult.Success)
                {
                    _logger.LogError("Failed to create returned record in Student service for mistake {MistakeId}", id);
                    return Ok(new MistakeEditResponse
                    {
                        Success = false,
                        Message = "创建退回记录失败"
                    });
                }
            }
            catch (RpcException ex)
            {
                _logger.LogError(ex, "创建退回记录服务调用失败, Id: {Id}", id);
                return Ok(new MistakeEditResponse
                {
                    Success = false,
                    Message = "创建退回记录失败：" + (ex.Status.Detail ?? "学生服务异常")
                });
            }

            var returnMistakeRequest = new Ruoyu.Study.Mistake.Contract.Protos.ReturnMistakeRequest
            {
                MistakeId = id,
                StudentId = studentId,
                ReturnReason = request.ReturnReason ?? ""
            };

            var returnResponse = await _mistakeClient.ReturnMistakeAsync(returnMistakeRequest, cancellationToken: cancellationToken);

            return Ok(new MistakeEditResponse
            {
                Success = returnResponse.Success,
                Message = returnResponse.Success
                    ? "退回成功"
                    : "退回失败：" + (returnResponse.ErrorMessage ?? "错题服务异常")
            });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "获取错题信息服务调用失败, Id: {Id}", id);
            return Ok(new MistakeEditResponse
            {
                Success = false,
                Message = "获取错题信息失败：" + (ex.Status.Detail ?? "错题服务异常")
            });
        }
    }
}

public class ReturnMistakeRequestDto
{
    public string? ReturnReason { get; set; }
}

public class MistakeDeleteResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class MistakeEditResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class UpdateMistakeRequestDto
{
    public int Subject { get; set; }
    public int Grade { get; set; }
    public int Type { get; set; }
    public string? Description { get; set; }
}

public class MistakeListResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int Total { get; set; }
    public int TotalPages { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<MistakeItem> Data { get; set; } = new();
}

public class MistakeItem
{
    public string Id { get; set; } = string.Empty;
    public int Status { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
    public int Subject { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public int Type { get; set; }
    public string ErrorTypeName { get; set; } = string.Empty;
    public string? ThumbnailUrl { get; set; }
    public string? ImageUrl { get; set; }
    public int ImageCount { get; set; }
    public string? Description { get; set; }
    public string? KnowledgePoint { get; set; }
    public List<string> ThumbnailUrls { get; set; } = new();
}

public class MistakeDetailResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public MistakeDetailItem? Data { get; set; }
}

public class MistakeDetailItem
{
    public string Id { get; set; } = string.Empty;
    public int Status { get; set; }
    public string StatusName { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public int Subject { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public int Type { get; set; }
    public string ErrorTypeName { get; set; } = string.Empty;
    public List<string> ImageUrls { get; set; } = new();
    public List<string> ThumbnailUrls { get; set; } = new();
    public int ImageCount { get; set; }
    public string? Description { get; set; }
    public string? KnowledgePoint { get; set; }
}

public static class Mappings
{
    private static readonly Dictionary<int, string> SubjectMap = new()
    {
        [1] = "数学", [2] = "语文", [3] = "英语", [4] = "物理",
        [5] = "化学", [6] = "生物", [7] = "历史", [8] = "地理", [9] = "政治",
    };

    private static readonly Dictionary<string, int> SubjectReverseMap = new()
    {
        ["数学"] = 1, ["语文"] = 2, ["英语"] = 3, ["物理"] = 4,
        ["化学"] = 5, ["生物"] = 6, ["历史"] = 7, ["地理"] = 8, ["政治"] = 9,
    };

    private static readonly Dictionary<int, string> GradeMap = new()
    {
        [1] = "一年级", [2] = "二年级", [3] = "三年级",
        [4] = "四年级", [5] = "五年级", [6] = "六年级",
        [7] = "初一", [8] = "初二", [9] = "初三",
        [10] = "高一", [11] = "高二", [12] = "高三",
    };

    private static readonly Dictionary<string, int> GradeReverseMap = new()
    {
        ["一年级"] = 1, ["二年级"] = 2, ["三年级"] = 3,
        ["四年级"] = 4, ["五年级"] = 5, ["六年级"] = 6,
        ["初一"] = 7, ["初二"] = 8, ["初三"] = 9,
        ["高一"] = 10, ["高二"] = 11, ["高三"] = 12,
    };

    private static readonly Dictionary<int, string> ErrorTypeMap = new()
    {
        [1] = "计算错误", [2] = "概念混淆", [3] = "审题不清",
        [4] = "方法错误", [5] = "粗心大意",
    };

    private static readonly Dictionary<int, string> StatusMap = new()
    {
        [1] = "待处理", [2] = "已处理",
    };

    public static string SubjectToName(int subject) =>
        SubjectMap.GetValueOrDefault(subject, "其他");

    public static int NameToSubject(string? name) =>
        name is not null && SubjectReverseMap.TryGetValue(name, out var v) ? v : 0;

    public static string GradeToName(int grade) =>
        GradeMap.GetValueOrDefault(grade, "其他");

    public static int NameToGrade(string? name) =>
        name is not null && GradeReverseMap.TryGetValue(name, out var v) ? v : 0;

    public static string ErrorTypeToName(int type) =>
        ErrorTypeMap.GetValueOrDefault(type, "其他");

    public static string StatusToName(int status) =>
        StatusMap.GetValueOrDefault(status, "未知");
}
