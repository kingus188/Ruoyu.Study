using Ruoyu.Study.Vocabulary.Contract.Protos;
using Ruoyu.Study.Vocabulary.Infra.Database.Entity;

namespace Ruoyu.Study.Vocabulary.Service;

internal static class Convertor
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

    public static VocabularyBookEntity ToEntity(this VocabularyBookDto dto)
    {
        return new VocabularyBookEntity
        {
            Id = dto.Id,
            BookName = dto.BookName,
            Description = dto.Description,
            Category = dto.Category,
            EducationLevel = dto.EducationLevel,
            Grade = dto.Grade
        };
    }

    public static VocabularyBookDto ToDto(this VocabularyBookEntity entity)
    {
        return new VocabularyBookDto
        {
            Id = entity.Id,
            BookName = entity.BookName,
            Description = entity.Description,
            Category = entity.Category ?? -1,
            EducationLevel = entity.EducationLevel ?? -1,
            Grade = entity.Grade ?? -1
        };
    }
}