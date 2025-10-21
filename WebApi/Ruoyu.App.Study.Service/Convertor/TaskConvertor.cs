using Ruoyu.App.Study.Dto;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Tools;

namespace Ruoyu.App.Study.Service.Convertor;

internal static class TaskConvertor
{
    internal static TaskInfoDto ToDto(this List<TaskItemView> entities)
    {
        return new TaskInfoDto
        {
            TaskId = entities[0].TaskId,
            AssignedDate = entities[0].AssignedDate,
            Subject = entities[0].Subject,
            Grade = entities[0].Grade,
            ItemCount = entities.Count,
            NeedsGrading = entities.Any(p => p.NeedsGrading())
        };
    }

    internal static TaskFullInfoDto ToFullDto(this List<TaskItemView> entities)
    {
        return new TaskFullInfoDto
        {
            TaskId = entities[0].TaskId,
            AssignedDate = entities[0].AssignedDate,
            Subject = entities[0].Subject,
            Grade = entities[0].Grade,
            ItemCount = entities.Count,
            Items = [.. entities.Select(p => new TaskItemDto
            {
                ItemId = p.ItemId,
                TaskId = p.TaskId,
                LibraryId = p.LibraryId,
                SubmissionDate = p.SubmissionDate,
                IsCorrect = p.IsCorrect ?? false,
                GradingDate = p.GradingDate
            })],
            NeedsGrading = entities.Any(p => p.NeedsGrading())
        };
    }

    internal static TaskItemDto ToDto(this TaskItemEntity entity, Func<byte[], byte[]> compress)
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
            ResultImg = entity.ResultImg == null ? null : ImageTool.ToBase64(compress(entity.ResultImg)),
            GradingImage = entity.GradingImg == null ? null : ImageTool.ToBase64(compress(entity.GradingImg))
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
}