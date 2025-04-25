using Ruoyu.App.Study.Dto;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Tools;

namespace Ruoyu.App.Study.Service.Convertor;

internal static class TaskConvertor
{
    internal static TaskUploadCacheDto ToDto(this TaskUploadCacheEntity entity)
    {
        return entity.ToDto((source) => source);
    }

    internal static TaskUploadCacheDto ToDto(this TaskUploadCacheEntity entity, Func<byte[], byte[]> compress)
    {
        return new TaskUploadCacheDto
        {
            Id = entity.Id,
            TaskItemId = entity.TaskItemId,
            Image = ImageTool.ToBase64(compress(entity.UploadImage))
        };
    }

    internal static TaskItemDto ToDto(this TaskEntity entity, Func<byte[], byte[]> compress)
    {
        return new TaskItemDto
        {
            ItemId = entity.ItemId,
            TaskId = entity.TaskId,
            LibraryId = entity.LibraryId,
            ResultTxt = entity.ResultTxt,
            SubmissionDate = entity.SubmissionDate,
            Feedback = entity.Feedback,
            GradingDate = entity.GradingDate,
            IsCorrect = entity.IsCorrect ?? false,
            ResultImg = ImageTool.ToBase64(compress(entity.ResultImg))
        };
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