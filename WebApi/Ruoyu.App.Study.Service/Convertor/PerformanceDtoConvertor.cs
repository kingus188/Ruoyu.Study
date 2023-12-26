using Ruoyu.App.Study.Dto;
using Ruoyu.Infrastructure.Study.Database.Entity;

namespace Ruoyu.App.Study.Service.Convertor;

internal static class PerformanceDtoConvertor
{
    public static PerformanceEty ToEntity(this PerformanceDto dto)
    {
        return new PerformanceEty
        {
            StudentId = dto.StudentId,
            Date = dto.Date,
            Answer = dto.Answer,
            Correct = dto.Correct,
            QuestionId = dto.QuestionId
        };
    }

    public static PerformanceDto ToDto(this PerformanceEty entity)
    {
        return new PerformanceDto
        {
            StudentId = entity.StudentId,
            Date = entity.Date,
            Answer = entity.Answer,
            Correct = entity.Correct,
            QuestionId = entity.QuestionId
        };
    }
}