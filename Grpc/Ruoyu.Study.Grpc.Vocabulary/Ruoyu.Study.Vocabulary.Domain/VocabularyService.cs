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

public static class VocabularyService
{
    public static (Infra.Database.Entity.Vocabulary word, List<VocabularyMeaning> meanings) GetDetail(
        string vocabularyId, string bookId)
    {
        var db = DbContainer.Get();
        return db.Executor.Execute(con => GetDetail(db, con, vocabularyId, bookId));
    }

    public static (Infra.Database.Entity.Vocabulary word, List<VocabularyMeaning> meanings) GetDetail(DbEngine db, IDbConnection con,
        string vocabularyId, string bookId)
    {
        var word = db.SelectById<Infra.Database.Entity.Vocabulary>(vocabularyId, con)
                   ?? throw new KeyNotFoundException("Word not found");
        var meanings = db.Select<VocabularyMeaning>(
            new WhereConditions()
                .Add(VocabularyMeaningTable.VocabularyId, vocabularyId)
                .Add(VocabularyMeaningTable.BookId, bookId),
            new OrderByCondition(VocabularyMeaningTable.PartOfSpeech), con);
        return (word, meanings);
    }

    public static List<Infra.Database.Entity.Vocabulary> Search(string keyword, 
        out int totalPages, out int totalCount, 
        int page = 1, int size = 20)
    {
        WhereConditions where = null;
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            where = new WhereConditions()
                .Add(VocabularyTable.Word, keyword, WhereOperator.Like);
        }

        var orderBy = new OrderByCondition(VocabularyTable.Word);

        return DbContainer.Get().PageSelect<Infra.Database.Entity.Vocabulary>(
            where, orderBy,
            new PageParam { PageNumber = page, PageSize = size },
            out totalPages, out totalCount
        );
    }

    public static Result<(Infra.Database.Entity.Vocabulary, VocabularyMeaning)> AddOrUpdate(
        Infra.Database.Entity.Vocabulary vocabulary, VocabularyMeaning meaning)
    {
        var db = DbContainer.Get();
        return db.Executor.Transaction(tran =>
        {
            var existingVoc = FindExisting(db, tran, vocabulary);
            var vocRes = existingVoc == null
                ? Add(db, tran, vocabulary)
                : Update(db, tran, existingVoc, vocabulary);

            if (!vocRes.Success)
                return Result<(Infra.Database.Entity.Vocabulary, VocabularyMeaning)>.Fail(vocRes.Error);

            var meanRes = VocabularyMeaningService.AddOrUpdate(db, tran, vocRes.Value.Id, meaning);
            return meanRes.Success
                ? Result<(Infra.Database.Entity.Vocabulary, VocabularyMeaning)>.Ok((vocRes.Value, meanRes.Value))
                : Result<(Infra.Database.Entity.Vocabulary, VocabularyMeaning)>.Fail(meanRes.Error);
        });
    }

    /**********************************************************************/

    private static Result<Infra.Database.Entity.Vocabulary> Add(DbEngine db, IDbTransaction tran, 
        Infra.Database.Entity.Vocabulary entity)
    {
        entity.Id = Guid.NewGuid().ToString();
        entity.CreatedAt = DateTime.UtcNow;
        entity.UpdatedAt = entity.CreatedAt;

        return db.Insert(entity, null, tran) == 1
            ? Result<Infra.Database.Entity.Vocabulary>.Ok(entity)
            : throw new Exception("Insert vocabulary failed");
    }

    private static Result<Infra.Database.Entity.Vocabulary> Update(DbEngine db, IDbTransaction tran,
        Infra.Database.Entity.Vocabulary existing, Infra.Database.Entity.Vocabulary entity)
    {
        var input = new InputValues();
        
        // 在添加到input的同时更新existing对象的属性
        if (!string.IsNullOrWhiteSpace(entity.Word)
            && entity.Word != existing.Word)
        {
            if (FindSameWord(db, tran, entity.Word) != null)
                throw new Exception("Word already exists");
            input.Add(VocabularyTable.Word, entity.Word);
            existing.Word = entity.Word;
        }
        if (!string.IsNullOrWhiteSpace(entity.Phonetic)
            && entity.Phonetic != existing.Phonetic)
        {
            input.Add(VocabularyTable.Phonetic, entity.Phonetic);
            existing.Phonetic = entity.Phonetic;
        }
        if (input.Items.Count == 0)
        {
            return Result<Infra.Database.Entity.Vocabulary>.Ok(existing);
        }
        
        // 更新更新时间
        existing.UpdatedAt = DateTime.UtcNow;
        input.Add(VocabularyTable.UpdatedAt, existing.UpdatedAt);

        var where = new WhereConditions().Add(VocabularyTable.Id, existing.Id);
        return db.Update(VocabularyTable.TableName, input, where, null, tran) == 1
            ? Result<Infra.Database.Entity.Vocabulary>.Ok(existing)
            : throw new Exception("Update failed");
    }

    private static Infra.Database.Entity.Vocabulary FindExisting(DbEngine db, IDbTransaction tran, 
        Infra.Database.Entity.Vocabulary entity)
    {
        if(!string.IsNullOrWhiteSpace(entity.Id))
        {
            return db.SelectById<Infra.Database.Entity.Vocabulary>(entity.Id, null, tran);
        }

        return FindSameWord(db, tran, entity.Word);
    }

    private static Infra.Database.Entity.Vocabulary FindSameWord(DbEngine db, IDbTransaction tran,
        string word)
    {
        return db.Select<Infra.Database.Entity.Vocabulary>(
            new WhereConditions().Add(VocabularyTable.Word, word), null, null, tran).FirstOrDefault();
    }

    /// <summary>
    /// 获取干扰释义（从VocabularyMeaningService中提取的逻辑）
    /// </summary>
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

    /// <summary>
    /// 获取干扰单词（根据选择的单词获取其他单词作为干扰选项）
    /// </summary>
    public static List<Infra.Database.Entity.Vocabulary> GetDistractorWords(DbEngine db, IDbConnection con,
        string wordId, string bookId, int count = 3)
    {
        const int pageSize = 100;
        if(count > pageSize)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        // 直接查询Vocabulary表，排除当前单词
        var where = new WhereConditions()
            .Add(VocabularyTable.Id, wordId, WhereOperator.NotEqual);
        
        // 固定按单词升序 / 降序 随机
        var orderBy = new OrderByCondition(VocabularyTable.Word, Guid.NewGuid().GetHashCode() % 2 == 0);

        // 先按固定顺序取 100 条
        var page = db.PageSelect<Infra.Database.Entity.Vocabulary>(
            where, orderBy,
            new PageParam { PageNumber = 1, PageSize = 100 },
            out _, out _, con);

        // 内存随机挑选 count 条
        return page.OrderBy(_ => Guid.NewGuid()).Take(count).ToList();
    }

}