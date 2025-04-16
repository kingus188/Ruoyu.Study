using Ruoyu.App.Study.Dto;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Tools;

namespace Ruoyu.App.Study.Service.Convertor;

internal static class TaskConvertor
{
    internal static TaskUploadCacheDto ToDto(this TaskUploadCacheEntity entity, bool isCompress = true)
    {
        return new TaskUploadCacheDto
        {
            Id = entity.Id,
            TaskItemId = entity.TaskItemId,
            Image = isCompress ? ImageTool.ToBase64(ThumbnailImage.Compress(entity.UploadImage)) : ImageTool.ToBase64(entity.UploadImage),
        };
    }

    internal static TaskItemDto ToDto(this TaskEntity entity, bool isCompress = true)
    {
        var ret = new TaskItemDto
        {
            ItemId = entity.ItemId,
            TaskId = entity.TaskId,
            LibraryId = entity.LibraryId,
            ResultTxt = entity.ResultTxt,
            SubmissionDate = entity.SubmissionDate,
            Feedback = entity.Feedback,
            GradingDate = entity.GradingDate,
            IsCorrect = entity.IsCorrect
        };

        if(entity.ResultImg is { Length: > 0 })
        {
            try
            {
                ret.ResultImg = isCompress ? ImageTool.ToBase64(ThumbnailImage.Compress(entity.ResultImg, 1024 * 1024, 300)) : ImageTool.ToBase64(entity.ResultImg);
            }
            catch
            {
                // ignore
            }
        }
        return ret;
    }

    internal static TaskUploadCacheInfo ToInfo(this TaskUploadCacheInfoDto dto)
    {
        return new TaskUploadCacheInfo
        {
            Id = dto.Id,
            TaskItemId = dto.TaskItemId,
        };
    }
}