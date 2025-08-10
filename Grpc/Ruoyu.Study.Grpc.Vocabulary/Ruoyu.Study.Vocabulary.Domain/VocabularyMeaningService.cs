using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Qz.Infra.Database.Params;
using Ruoyu.Study.Vocabulary.Infra.Database.Entity;
using Ruoyu.Study.Vocabulary.Infra.Database.Table;
using System;
using System.Collections.Generic;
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

        var existing = FindExisting(db, tran, 
            vocabularyId, entity.BookId, entity.PartOfSpeech);
        return existing == null
            ? Add(db, tran, vocabularyId, entity)
            : Update(db, tran, existing, entity);
    }

    public static List<VocabularyMeaning> GetDistractorMeanings(DbEngine db, IDbConnection con,
        string wordId, string bookId, int count = 3)
    {
        const int pageSize = 100;
        if(count > pageSize)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        // 固定按 wordId 升序 / 降序 随机
        var orderBy = new OrderByCondition(VocabularyMeaningTable.VocabularyId, Guid.NewGuid().GetHashCode() % 2 == 0);

        // 先按固定顺序取 100 条
        var page = db.PageSelect<VocabularyMeaning>(
            new WhereConditions()
                .Add(VocabularyMeaningTable.BookId, bookId)
                .Add(VocabularyMeaningTable.VocabularyId, wordId, WhereOperator.NotEqual),
            orderBy,
            new PageParam { PageNumber = 1, PageSize = 100 },
            out _, out _, con);

        // 内存随机挑选 count 条
        return page.OrderBy(_ => Guid.NewGuid()).Take(count).ToList();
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
        if (!string.IsNullOrWhiteSpace(meaning.PartOfSpeech) && meaning.PartOfSpeech != existing.PartOfSpeech)
            input.Add(VocabularyMeaningTable.PartOfSpeech, meaning.PartOfSpeech);
        if (!string.IsNullOrWhiteSpace(meaning.Meaning) && meaning.Meaning != existing.Meaning)
            input.Add(VocabularyMeaningTable.Meaning, meaning.Meaning);
        if (!string.IsNullOrWhiteSpace(meaning.Example) && meaning.Example != existing.Example)
            input.Add(VocabularyMeaningTable.Example, meaning.Example);

        if (input.Items.Count == 0)
            return Result<VocabularyMeaning>.Ok(existing);

        input.Add(VocabularyMeaningTable.UpdatedAt, DateTime.UtcNow);
        var where = new WhereConditions().Add(VocabularyMeaningTable.Id, meaning.Id);

        return db.Update(VocabularyMeaningTable.TableName, input, where, null, tran) == 1
            ? Result<VocabularyMeaning>.Ok(meaning)
            : Result<VocabularyMeaning>.Fail("Update meaning failed");
    }
}