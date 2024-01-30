using Ruoyu.App.Study.Dto;
using Ruoyu.Infrastructure.Study.Database.Entity;

namespace Ruoyu.App.Study.Service.Convertor;

internal static class PerformanceDtoConvertor
{
    public static PerformanceEty ToEntity(this AddPerformanceDto dto)
    {
        return new PerformanceEty
        {
            Subject = dto.Subject,
            Date = dto.Date,
            Answer = dto.Answer,
            Correct = dto.Correct,
            QuestionId = dto.QuestionId
        };
    }

    public static PerformanceEty ToEntity(this UpdatePerformanceDto dto)
    {
        return new PerformanceEty
        {
            Id = dto.Id,
            Subject = dto.Subject,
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
            Id = entity.Id,
            Subject = entity.Subject,
            Date = entity.Date,
            Answer = entity.Answer,
            Correct = entity.Correct,
            QuestionId = entity.QuestionId
        };
    }
}