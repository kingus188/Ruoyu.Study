using Ruoyu.App.Study.Dto;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Tools;

namespace Ruoyu.App.Study.Service.Convertor;

internal static class TaskConvertor
{
    internal static TaskInfoDto ToDto(this List<TaskView> entities)
    {
        return new TaskInfoDto
        {
            TaskId = entities[0].TaskId,
            AssignedDate = entities[0].AssignedDate,
            Subject = entities[0].Subject,
            Grade = entities[0].Grade,
            ItemCount = entities.Count
        };
    }

    internal static TaskFullInfoDto ToFullDto(this List<TaskView> entities)
    {
        return new TaskFullInfoDto
        {
            TaskId = entities[0].TaskId,
            AssignedDate = entities[0].AssignedDate,
            Subject = entities[0].Subject,
            Grade = entities[0].Grade,
            ItemCount = entities.Count,
            Items = [.. entities.Select(p => p.ToDto())]
        };
    }

    internal static TaskItemDto ToDto(this TaskEntity entity, Func<byte[], byte[]> compress)
    {
        return new TaskItemDto
        {
            ItemId = entity.ItemId,
            TaskId = entity.TaskId,
            LibraryId = entity.LibraryId,
            Comments = entity.Comments,
            ResultTxt = entity.ResultTxt,
            SubmissionDate = entity.SubmissionDate,
            Feedback = entity.Feedback,
            GradingDate = entity.GradingDate,
            IsCorrect = entity.IsCorrect ?? false,
            ResultImg = ImageTool.ToBase64(compress(entity.ResultImg))
        };
    }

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

    internal static TaskUploadCacheInfo ToInfo(this TaskUploadCacheInfoDto dto)
    {
        return new TaskUploadCacheInfo
        {
            Id = dto.Id,
            TaskItemId = dto.TaskItemId,
        };
    }

    private static TaskItemDto ToDto(this TaskView entity)
    {
        return new TaskItemDto
        {
            ItemId = entity.ItemId,
            TaskId = entity.TaskId,
            LibraryId = entity.LibraryId,
            SubmissionDate = entity.SubmissionDate,
            IsCorrect = entity.IsCorrect ?? false,
            GradingDate = entity.GradingDate
        };
    }
}