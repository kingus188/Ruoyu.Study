using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Ruoyu.Study.Vocabulary.Infra.Database.Entity;
using Ruoyu.Study.Vocabulary.Infra.Database.Table;
using System;
using System.Data;
using System.Linq;

namespace Ruoyu.Study.Vocabulary.Domain;

public static class VocabularyMeaningService
{
    internal static Result<VocabularyMeaning> AddOrUpdate(DbEngine db, IDbTransaction tran,
        string vocabularyId, VocabularyMeaning entity)
    {
        if(string.IsNullOrWhiteSpace(vocabularyId))
            throw new ArgumentNullException(nameof(vocabularyId)); 
        if(entity == null)
            throw new ArgumentNullException(nameof(entity));
        if (string.IsNullOrWhiteSpace(entity.BookId))
            throw new ArgumentNullException($"Book Id can not be null");
        if (string.IsNullOrWhiteSpace(entity.PartOfSpeech))
            throw new ArgumentNullException($"Part of speech can not be null");
        if (string.IsNullOrWhiteSpace(entity.Meaning))
            throw new ArgumentNullException($"Meaning can not be null");

        var existing = FindExisting(db, tran, 
            vocabularyId, entity.BookId, entity.PartOfSpeech);
        return existing == null
            ? Add(db, tran, vocabularyId, entity)
            : Update(db, tran, existing, entity);
    }


    /**********************************************************/

    private static VocabularyMeaning FindExisting(DbEngine db, IDbTransaction tran,
        string vid, string bid, string pos) =>
        db.Select<VocabularyMeaning>(
            new WhereConditions()
                .Add(VocabularyMeaningTable.VocabularyId, vid)
                .Add(VocabularyMeaningTable.BookId, bid)
                .Add(VocabularyMeaningTable.PartOfSpeech, pos),
            null, null, tran).FirstOrDefault();

    private static Result<VocabularyMeaning> Add(DbEngine db, IDbTransaction tran,
        string vocabularyId, VocabularyMeaning meaning)
    {
        meaning.Id = Guid.NewGuid().ToString();
        meaning.VocabularyId = vocabularyId;
        meaning.CreatedAt = meaning.UpdatedAt = DateTime.UtcNow;

        return db.Insert(meaning, null, tran) != 1
        ? Result<VocabularyMeaning>.Fail("Insert meaning failed")
        : Result<VocabularyMeaning>.Ok(meaning);
    }

    private static Result<VocabularyMeaning> Update(DbEngine db, IDbTransaction tran, 
        VocabularyMeaning existing, VocabularyMeaning meaning)
    {
        var input = new InputValues();
        
        // 先更新existing对象的属性
        if (!string.IsNullOrWhiteSpace(meaning.PartOfSpeech) && meaning.PartOfSpeech != existing.PartOfSpeech)
        {
            input.Add(VocabularyMeaningTable.PartOfSpeech, meaning.PartOfSpeech);
            existing.PartOfSpeech = meaning.PartOfSpeech;
        }
        if (!string.IsNullOrWhiteSpace(meaning.Meaning) && meaning.Meaning != existing.Meaning)
        {
            input.Add(VocabularyMeaningTable.Meaning, meaning.Meaning);
            existing.Meaning = meaning.Meaning;
        }
        if (!string.IsNullOrWhiteSpace(meaning.Example) && meaning.Example != existing.Example)
        {
            input.Add(VocabularyMeaningTable.Example, meaning.Example);
            existing.Example = meaning.Example;
        }

        if (input.Items.Count == 0)
            return Result<VocabularyMeaning>.Ok(existing);

        // 更新更新时间
        existing.UpdatedAt = DateTime.UtcNow;
        input.Add(VocabularyMeaningTable.UpdatedAt, existing.UpdatedAt);
        
        var where = new WhereConditions().Add(VocabularyMeaningTable.Id, existing.Id);

        return db.Update(VocabularyMeaningTable.TableName, input, where, null, tran) == 1
            ? Result<VocabularyMeaning>.Ok(existing)
            : Result<VocabularyMeaning>.Fail("Update meaning failed");
    }
}