using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Grpc.Core;
using Mapster;
using Ruoyu.Study.Homework.Contract.Protos;
using Ruoyu.Study.Homework.Domain.Models;
using Ruoyu.Study.Homework.Domain.Services;

namespace Ruoyu.Study.Homework.Service;

public class HomeworkServiceImpl : HomeworkGrpcService.HomeworkGrpcServiceBase
{
    private readonly HomeworkDomainService _homeworkService;

    public HomeworkServiceImpl(HomeworkDomainService homeworkService)
    {
        _homeworkService = homeworkService;
    }

    public override async Task<CreateHomeworkResponse> CreateHomework(CreateHomeworkRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "缺少学生ID"));

        if (request.Subject < 0 || request.Subject > 9)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "学科值无效（有效范围：0-9）"));

        if (request.Grade < 0 || request.Grade > 12)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "年级值无效（有效范围：0-12）"));

        var hasImages = request.ImagePaths?.Count > 0;
        var hasComments = !string.IsNullOrWhiteSpace(request.Comments);

        if (!hasImages && !hasComments)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "作业图片和备注不能同时为空，至少需要提供一项"));

        var homework = new HomeworkModel
        {
            StudentId = request.StudentId,
            Subject = request.Subject,
            Grade = request.Grade,
            Title = request.Title,
            Deadline = !string.IsNullOrEmpty(request.Deadline)
                ? DateTimeOffset.Parse(request.Deadline)
                : null
        };

        var imagePaths = hasImages ? new List<string>(request.ImagePaths!) : (List<string>?)null;

        try
        {
            var (createdHomework, _) = await _homeworkService.CreateHomeworkAsync(homework, imagePaths, request.Comments);

            return new CreateHomeworkResponse
            {
                Success = true,
                HomeworkId = createdHomework.Id.ToString()
            };
        }
        catch (HomeworkValidationException ex)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, ex.Message));
        }
    }

    public override async Task<GetHomeworkResponse> GetHomework(GetHomeworkRequest request, ServerCallContext context)
    {
        var (homework, detail) = await _homeworkService.GetHomeworkAsync(Guid.Parse(request.HomeworkId));
        if (homework == null || homework.StudentId != request.StudentId)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Homework not found"));
        }

        var response = new GetHomeworkResponse
        {
            Homework = MapHomeworkDto(homework),
            Detail = detail != null ? new HomeworkDetailDto
            {
                HomeworkId = detail.HomeworkId.ToString(),
                ImagePaths = { detail.ImagePaths },
                Comments = detail.Comments ?? string.Empty
            } : null
        };
        return response;
    }

    public override async Task<HomeworkPageResult> GetHomeworkList(GetHomeworkListRequest request, ServerCallContext context)
    {
        var (items, totalCount) = await _homeworkService.GetHomeworkListAsync(
            request.StudentId,
            request.Subject,
            request.Grade,
            (int)request.Status,
            request.Page,
            request.Size
        );

        var result = new HomeworkPageResult
        {
            PageMeta = new PageMeta
            {
                Page = request.Page,
                Size = request.Size,
                TotalCount = totalCount,
                TotalPages = (totalCount + request.Size - 1) / request.Size
            }
        };
        result.Items.AddRange(items.Select(MapHomeworkDto));
        return result;
    }

    public override async Task<BoolResponse> UpdateHomework(UpdateHomeworkRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.HomeworkId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "缺少作业ID"));

        try
        {
            var success = await _homeworkService.UpdateHomeworkAsync(
                Guid.Parse(request.HomeworkId),
                entity =>
                {
                    if (request.Subject > 0) entity.Subject = request.Subject;
                    if (request.Grade > 0) entity.Grade = request.Grade;
                    if (!string.IsNullOrEmpty(request.Title)) entity.Title = request.Title;
                    if (!string.IsNullOrEmpty(request.Deadline))
                        entity.Deadline = DateTimeOffset.Parse(request.Deadline);
                },
                detail =>
                {
                    if (!string.IsNullOrEmpty(request.Comments))
                        detail.Comments = request.Comments;
                });

            return new BoolResponse { Success = success };
        }
        catch (HomeworkValidationException ex)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, ex.Message));
        }
    }

    public override async Task<BoolResponse> DeleteHomework(IdRequest request, ServerCallContext context)
    {
        var success = await _homeworkService.DeleteHomeworkAsync(Guid.Parse(request.Id));
        return new BoolResponse { Success = success };
    }

    public override async Task<BoolResponse> SubmitHomework(SubmitHomeworkRequest request, ServerCallContext context)
    {
        var imagePaths = request.ImagePaths?.Count > 0
            ? new List<string>(request.ImagePaths)
            : null;

        var success = await _homeworkService.SubmitHomeworkAsync(
            Guid.Parse(request.HomeworkId),
            request.StudentId,
            imagePaths,
            request.Comments);

        return new BoolResponse { Success = success };
    }

    public override async Task<BoolResponse> ReviewHomework(ReviewHomeworkRequest request, ServerCallContext context)
    {
        var success = await _homeworkService.ReviewHomeworkAsync(
            Guid.Parse(request.HomeworkId),
            request.ReviewerId,
            request.ReviewComments,
            request.Score);

        return new BoolResponse { Success = success };
    }

    public override async Task<BoolResponse> LogHomeworkProcess(LogHomeworkProcessRequest request, ServerCallContext context)
    {
        var success = await _homeworkService.LogHomeworkProcessAsync(
            Guid.Parse(request.HomeworkId),
            request.StudentId,
            request.Action,
            request.Details);

        return new BoolResponse { Success = success };
    }

    public override async Task<ProcessLogListResponse> GetHomeworkProcessHistory(IdRequest request, ServerCallContext context)
    {
        var logs = await _homeworkService.GetHomeworkProcessHistoryAsync(Guid.Parse(request.Id));
        var response = new ProcessLogListResponse();
        response.Logs.AddRange(logs.Adapt<ProcessLogDto[]>());
        return response;
    }

    private static HomeworkDto MapHomeworkDto(HomeworkModel homework)
    {
        return new HomeworkDto
        {
            Id = homework.Id.ToString(),
            StudentId = homework.StudentId ?? string.Empty,
            Subject = homework.Subject,
            Grade = homework.Grade,
            Title = homework.Title ?? string.Empty,
            Status = (HomeworkStatus)homework.Status,
            Deadline = homework.Deadline.HasValue
                ? homework.Deadline.Value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'")
                : string.Empty,
            CreatedAt = homework.CreatedAt == DateTimeOffset.MinValue
                ? string.Empty
                : homework.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"),
            UpdatedAt = homework.UpdatedAt.HasValue
                ? homework.UpdatedAt.Value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'")
                : string.Empty
        };
    }
}
