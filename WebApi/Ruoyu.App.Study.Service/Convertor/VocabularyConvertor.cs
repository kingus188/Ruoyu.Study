using Ruoyu.App.Study.Dto;
using Ruoyu.Infrastructure.Study.Database.Entity.Study;

namespace Ruoyu.App.Study.Service.Convertor;

internal static class VocabularyConvertor
{
    public static VocabularyEntity ToEntity(this VocabularyDto dto)
    {
        return new VocabularyEntity
        {
            Id = dto.Id,
            Word = dto.Word,
            Phonetic = dto.Phonetic,
            PartOfSpeech = dto.PartOfSpeech,
            Meaning = dto.Meaning,
            Example = dto.Example,
            MultiMeaning = dto.MultiMeaning
        };
    }

    public static VocabularyDto ToDto(this VocabularyEntity entity)
    {
        return new VocabularyDto
        {
            Id = entity.Id,
            Word = entity.Word,
            Phonetic = entity.Phonetic,
            PartOfSpeech = entity.PartOfSpeech,
            Meaning = entity.Meaning,
            Example = entity.Example,
            MultiMeaning = entity.MultiMeaning
        };
    }
}