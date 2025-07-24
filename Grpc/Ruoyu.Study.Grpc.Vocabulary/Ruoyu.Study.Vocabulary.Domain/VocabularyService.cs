using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Qz.Infra.Database.Params;
using Ruoyu.Study.Vocabulary.Infra.Database.Entity;
using Ruoyu.Study.Vocabulary.Infra.Database.Table;
using System;
using System.Collections.Generic;
using System.Data;

namespace Ruoyu.Study.Vocabulary.Domain;

public static class VocabularyService
{
    public static Result<Infra.Database.Entity.Vocabulary> Add(Infra.Database.Entity.Vocabulary entity)
    {
        var db = DbContainer.Get();
        using var con = db.Executor.GetConnection();
        try
        {
            con.Open();
            if (Exists(entity.Word, con))
                return Result<Infra.Database.Entity.Vocabulary>.Fail("Word already exists");

            entity.Id = Guid.NewGuid().ToString();
            entity.CreatedAt = DateTime.UtcNow;
            entity.UpdatedAt = entity.CreatedAt;

            return db.Insert(entity, con) == 1
                ? Result<Infra.Database.Entity.Vocabulary>.Ok(entity)
                : Result<Infra.Database.Entity.Vocabulary>.Fail("Insert failed");
        }
        catch (Exception ex)
        {
            return Result<Infra.Database.Entity.Vocabulary>.Fail(ex.Message);
        }
        finally
        {
            con.Close();
        }
    }

    public static Result<Infra.Database.Entity.Vocabulary> Update(Infra.Database.Entity.Vocabulary entity)
    {
        var dbEngine = DbContainer.Get();
        return dbEngine.Executor.Execute(con =>
        {
            var existing = Get(entity.Id, con);
            if (existing == null)
                return Result<Infra.Database.Entity.Vocabulary>.Fail("Word not found");

            var input = new InputValues();

            if (!string.IsNullOrWhiteSpace(entity.Word) && entity.Word != existing.Word)
            {
                if (Exists(entity.Word, con))
                    return Result<Infra.Database.Entity.Vocabulary>.Fail("Word already exists");
                input.Add(VocabularyTable.Word, entity.Word);
            }

            if (!string.IsNullOrWhiteSpace(entity.Phonetic) && entity.Phonetic != existing.Phonetic)
                input.Add(VocabularyTable.Phonetic, entity.Phonetic);

            if (!string.IsNullOrWhiteSpace(entity.PartOfSpeech) && entity.PartOfSpeech != existing.PartOfSpeech)
                input.Add(VocabularyTable.PartOfSpeech, entity.PartOfSpeech);

            if (!string.IsNullOrWhiteSpace(entity.Meaning) && entity.Meaning != existing.Meaning)
                input.Add(VocabularyTable.Meaning, entity.Meaning);

            if (!string.IsNullOrWhiteSpace(entity.Example) && entity.Example != existing.Example)
                input.Add(VocabularyTable.Example, entity.Example);

            if (input.Items.Count == 0)
                return Result<Infra.Database.Entity.Vocabulary>.Fail("No changes detected");

            input.Add(VocabularyTable.UpdatedAt, DateTime.UtcNow);
            var where = new WhereConditions().Add(VocabularyTable.Id, entity.Id);

            return dbEngine.Update(VocabularyTable.TableName, input, where, con) == 1
                ? Result<Infra.Database.Entity.Vocabulary>.Ok(entity)
                : Result<Infra.Database.Entity.Vocabulary>.Fail("Update failed");
        });
    }

    public static Result<VocabularyMeaning> AddMeaning(string vocabularyId, VocabularyMeaning meaning)
    {
        var db = DbContainer.Get();
        return db.Executor.Execute(con =>
        {
            var voc = Get(vocabularyId, con);
            if (voc == null)
                return Result<VocabularyMeaning>.Fail("Word not found");

            // 1. 与主表同词性/释义冲突
            if (voc.PartOfSpeech == meaning.PartOfSpeech)
                return Result<VocabularyMeaning>.Fail("Duplicate meaning exists in main table");

            // 2. 副表同词性冲突
            if (db.Exist(VocabularyMeaningTable.TableName,
                    new WhereConditions()
                        .Add(VocabularyMeaningTable.VocabularyId, vocabularyId)
                        .Add(VocabularyMeaningTable.PartOfSpeech, meaning.PartOfSpeech),
                    con))
                return Result<VocabularyMeaning>.Fail("Part of speech already exists");

            meaning.Id = Guid.NewGuid().ToString();
            meaning.VocabularyId = vocabularyId;
            meaning.CreatedAt = meaning.UpdatedAt = DateTime.UtcNow;

            if (db.Insert(meaning, con) != 1)
                return Result<VocabularyMeaning>.Fail("Insert meaning failed");

            db.Update(VocabularyTable.TableName,
                new InputValues().Add(VocabularyTable.MultiMeaning, true),
                new WhereConditions().Add(VocabularyTable.Id, vocabularyId), con);

            return Result<VocabularyMeaning>.Ok(meaning);
        });
    }

    public static Result<VocabularyMeaning> UpdateMeaning(VocabularyMeaning meaning)
    {
        var db = DbContainer.Get();
        return db.Executor.Execute(con =>
        {
            var existing = db.SelectById<VocabularyMeaning>(meaning.Id, con);
            if (existing == null)
                return Result<VocabularyMeaning>.Fail("Meaning not found");

            var input = new InputValues();
            if (!string.IsNullOrWhiteSpace(meaning.PartOfSpeech) && meaning.PartOfSpeech != existing.PartOfSpeech)
                input.Add(VocabularyMeaningTable.PartOfSpeech, meaning.PartOfSpeech);
            if (!string.IsNullOrWhiteSpace(meaning.Meaning) && meaning.Meaning != existing.Meaning)
                input.Add(VocabularyMeaningTable.Meaning, meaning.Meaning);
            if (!string.IsNullOrWhiteSpace(meaning.Example) && meaning.Example != existing.Example)
                input.Add(VocabularyMeaningTable.Example, meaning.Example);

            if (input.Items.Count == 0)
                return Result<VocabularyMeaning>.Fail("No changes detected");

            input.Add(VocabularyMeaningTable.UpdatedAt, DateTime.UtcNow);
            var where = new WhereConditions().Add(VocabularyMeaningTable.Id, meaning.Id);

            return db.Update(VocabularyMeaningTable.TableName, input, where, con) == 1
                ? Result<VocabularyMeaning>.Ok(meaning)
                : Result<VocabularyMeaning>.Fail("Update failed");
        });
    }

    public static (Infra.Database.Entity.Vocabulary word, List<VocabularyMeaning> meanings) GetDetail(string id)
    {
        return DbContainer.Get().Executor.Execute(con =>
        {
            var word = Get(id, con) ?? throw new KeyNotFoundException("Word not found");
            var meanings = DbContainer.Get().Select<VocabularyMeaning>(
                new WhereConditions().Add(VocabularyMeaningTable.VocabularyId, id),
                new OrderByCondition(VocabularyMeaningTable.PartOfSpeech), con);
            return (word, meanings);
        });
    }

    public static List<Infra.Database.Entity.Vocabulary> Search(string keyword, out int totalPages, out int totalCount, int page = 1, int size = 20)
    {
        var where = new WhereConditions()
            .Add(VocabularyTable.Word, keyword, WhereOperator.Like);
        var orderBy = new OrderByCondition(VocabularyTable.Word);

        return DbContainer.Get().PageSelect<Infra.Database.Entity.Vocabulary>(
            where, orderBy,
            new PageParam { PageNumber = page, PageSize = size },
            out totalPages, out totalCount
        );
    }

    #region private method

    private static Infra.Database.Entity.Vocabulary Get(string id, IDbConnection con)
    {
        return DbContainer.Get().SelectById<Infra.Database.Entity.Vocabulary>(id, con);
    }

    private static bool Exists(string word, IDbConnection con)
    {
        var where = new WhereConditions().Add(VocabularyTable.Word, word);
        return DbContainer.Get().Exist(VocabularyTable.TableName, where, con);
    }

    #endregion
}