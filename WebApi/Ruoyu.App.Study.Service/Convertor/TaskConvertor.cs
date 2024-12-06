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

    internal static TaskUploadCacheInfo ToInfo(this TaskUploadCacheInfoDto dto)
    {
        return new TaskUploadCacheInfo
        {
            Id = dto.Id,
            TaskItemId = dto.TaskItemId,
        };
    }
}