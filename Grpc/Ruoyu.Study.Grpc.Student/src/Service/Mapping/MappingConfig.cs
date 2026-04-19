using Mapster;
using Ruoyu.Study.Student.Contract.Protos;
using Ruoyu.Study.Student.Database.Entities;

namespace Ruoyu.Study.Student.Service.Mapping;

public static class MappingConfig
{
    public static void Configure()
    {
        TypeAdapterConfig<StudentProfileEntity, StudentProfileDto>.NewConfig()
            .Map(dest => dest.Id, src => src.Id.ToString())
            .Map(dest => dest.Level, src => (StudentLevel)src.Level)
            .Map(dest => dest.CreatedAt, src => src.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"))
            .Map(dest => dest.UpdatedAt, src => src.UpdatedAt.ToString("yyyy-MM-dd HH:mm:ss"));

        TypeAdapterConfig<StudentVocabularyEntity, StudentVocabularyDto>.NewConfig()
            .Map(dest => dest.Id, src => src.Id.ToString())
            .Map(dest => dest.MasteryLevel, src => (MasteryLevel)src.MasteryLevel)
            .Map(dest => dest.NextReview, src => src.NextReview.ToString("yyyy-MM-dd HH:mm:ss"))
            .Map(dest => dest.LastReview, src => src.LastReview?.ToString("yyyy-MM-dd HH:mm:ss") ?? "");
    }
}
