using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Common;
using Ruoyu.Infrastructure.Study.Database.Entity.Question;
using Ruoyu.Infrastructure.Study.Tools;

namespace Ruoyu.App.Study.Service.Convertor;

internal static class QuestionConvertor
{
    internal static QuestionDto ToDto(this QuestionEntity entity)
    {
        return entity.ToDto(ThumbnailImage.Compress2M1280);
    }

    internal static QuestionDto ToDto(this QuestionEntity entity, Func<byte[], byte[]> compress)
    {
        return new QuestionDto
        {
            Id = entity.Id,
            StudentId = entity.StudentId,
            Content = entity.Content,
            CreatedAt = entity.CreatedAt,
            Height = entity.Height,
            Level = entity.Level,
            MistakeId = entity.MistakeId,
            Picture = ImageTool.ToBase64(compress(entity.Picture)),
            Type = entity.Type,
            UpdatedAt = entity.UpdatedAt,
            UserId = entity.UserId,
            Width = entity.Width
        };
    }

    internal static QuestionEntity ToEntity(this AddQuestionDto dto)
    {
        return new QuestionEntity
        {
            Level = dto.Level,
            Type = dto.Type,
            Picture = ImageTool.FromBase64(dto.Picture),
            Content = dto.Content
        };
    }
}