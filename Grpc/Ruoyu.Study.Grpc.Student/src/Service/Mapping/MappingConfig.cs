using Mapster;
using Ruoyu.Study.Student.Contract.Protos;
using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Service.Mapping;

public static class MappingConfig
{
    public static void Configure()
    {
        TypeAdapterConfig<StudentProfileModel, StudentProfileDto>.NewConfig()
            .Map(dest => dest.Id, src => src.Id.ToString())
            .Map(dest => dest.Level, src => (Contract.Protos.StudentLevel)src.Level)
            .Map(dest => dest.CreatedAt, src => src.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"))
            .Map(dest => dest.UpdatedAt, src => src.UpdatedAt.ToString("yyyy-MM-dd HH:mm:ss"));
    }
}
