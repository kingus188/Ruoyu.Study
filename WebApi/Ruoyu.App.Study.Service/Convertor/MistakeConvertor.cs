using Ruoyu.App.Study.Dto;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Tools;

namespace Ruoyu.App.Study.Service.Convertor;

internal static class MistakeConvertor
{
    internal static MistakeEntity ToEntityForAdd(this AddMistakeDto dto, StudentEntity student)
    {
        var mistake = new MistakeEntity
        {
            Subject = dto.SubjectId,
            Grade = dto.Grade,
            Source = ImageTool.FromBase64(dto.ImageData)
        };

        if (mistake.Grade <= 0)
        {
            mistake.Grade = student.Grade;
        }

        return mistake;
    }

    internal static MistakeEntity ToEntityForUpdate(this MistakeDto dto)
    {
        if (string.IsNullOrEmpty(dto.Id))
        {
            throw new ArgumentNullException(nameof(dto));
        }

        var entity = new MistakeEntity
        {
            Id = dto.Id,
        };
        if (dto.SubjectId > 0) entity.Subject = dto.SubjectId;
        if (dto.Grade > 0) entity.Grade = dto.Grade;
        if (!string.IsNullOrEmpty(dto.ImageData)) entity.Source = ImageTool.FromBase64(dto.ImageData);
        if (dto.Date > DateTime.MinValue) entity.Date = dto.Date;

        return entity;
    }

    internal static MistakeDto ToDto(this MistakeEntity entity, bool compress)
    {
        return entity.ToDto(compress
            ? (source) => ThumbnailImage.Compress(source)
            : (source) => source);
    }

    internal static MistakeDto ToDto(this MistakeEntity entity, Func<byte[], byte[]> compress)
    {
        return new MistakeDto
        {
            Id = entity.Id,
            SubjectId = entity.Subject,
            Date = entity.Date,
            Grade = entity.Grade,
            ImageData = ImageTool.ToBase64(compress(entity.Source)),
            Archived = entity.Archived()
        };
    }

    internal static MistakeProcessLogDto ToListDto(this MistakeProcessLogEntity entity)
    {
        return new MistakeProcessLogDto
        {
            Id = entity.Id,
            MistakeId = entity.MistakeId,
            Date = entity.Date,
            Pass = entity.Pass,
            Action = entity.Action,
            Comments = entity.Comments
        };
    }

    internal static MistakeProcessLogDto ToDto(this MistakeProcessLogEntity entity)
    {
        var dto = entity.ToListDto();
        dto.Image = ImageTool.ToBase64(Compress(entity.Image));
        return dto;
    }

    internal static byte[] Compress(byte[] imgData)
    {
        return ThumbnailImage.Compress(imgData, 2 * 1024 * 1024, 720);
    }
}