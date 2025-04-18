using Ruoyu.App.Study.Dto;
using Ruoyu.Infrastructure.Study.Database.Entity.Question;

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
            Picture = entity.Picture,
            Type = entity.Type,
            UpdatedAt = entity.UpdatedAt,
            UserId = entity.UserId,
            Width = entity.Width
        };
    }
}