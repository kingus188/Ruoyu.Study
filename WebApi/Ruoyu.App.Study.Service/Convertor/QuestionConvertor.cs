using Ruoyu.App.Study.Dto;
using Ruoyu.Infrastructure.Study.Database.Entity.Question;
using Ruoyu.Infrastructure.Study.Tools;

namespace Ruoyu.App.Study.Service.Convertor;

internal static class QuestionConvertor
{
    internal static QuestionDto ToDto(this QuestionEntity entity)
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
            Picture = ImageTool.ToBase64(ThumbnailImage.Compress(entity.Picture, 3*1024 * 1024, 1280)),
            Type = entity.Type,
            UpdatedAt = entity.UpdatedAt,
            UserId = entity.UserId,
            Width = entity.Width
        };
    }
}