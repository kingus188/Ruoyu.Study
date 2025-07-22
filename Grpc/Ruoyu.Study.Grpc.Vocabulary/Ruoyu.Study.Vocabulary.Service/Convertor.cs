using Ruoyu.Study.Vocabulary.Contract.Protos;
using Ruoyu.Study.Vocabulary.Infra.Database.Entity;

namespace Ruoyu.Study.Vocabulary.Service;

internal static class Convertor
{
    public static Infra.Database.Entity.Vocabulary ToEntity(this VocabularyDto dto)
    {
        return new Infra.Database.Entity.Vocabulary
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

    public static VocabularyDto ToDto(this Infra.Database.Entity.Vocabulary entity)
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