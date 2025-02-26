using Ruoyu.App.Study.Dto;
using Ruoyu.Infrastructure.Study.Database.Entity.Study;

namespace Ruoyu.App.Study.Service.Convertor;

internal static class KnowledgeConvertor
{
    internal static KnowledgeDto ToDto(this KnowledgeEntity entity)
    {
        var dto = new KnowledgeDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Description = entity.Description,
            ParentId = entity.ParentId,
            Subject = entity.Subject,
            Grade = entity.Grade
        };

        return dto;
    }

    internal static KnowledgeEntity ToEntity(this AddKnowledgeDto dto)
    {
        return new KnowledgeEntity
        {
            ParentId = dto.ParentId,
            Name = dto.Name,
            Description = dto.Description,
            Subject = dto.Subject,
            Grade = dto.Grade
        };
    }

    internal static KnowledgeEntity ToEntity(this KnowledgeDto dto)
    {
        var entity = (dto as AddKnowledgeDto).ToEntity();
        entity.Id = dto.Id;
        return entity;
    }
}