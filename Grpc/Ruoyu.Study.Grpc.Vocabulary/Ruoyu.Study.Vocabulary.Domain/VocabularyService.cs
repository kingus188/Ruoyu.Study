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
    public static bool Add(VocabularyEntity entity, out bool isDuplicate)
    {
        var dbEngine = DbContainer.Get();
        using var con = dbEngine.Executor.GetConnection();
        try
        {
            con.Open();
            isDuplicate = Exists(entity.Word, con);
            if (isDuplicate) return false;

            entity.Id = Guid.NewGuid().ToString();
            entity.CreatedAt = DateTime.UtcNow;
            return dbEngine.Insert(entity, con) == 1;
        }
        finally
        {
            con.Close();
        }
    }

    public static bool Delete(string id)
    {
        return DbContainer.Get().Executor.Execute(con =>
        {
            if (VocabularyBookEntryService.ExistsInAnyBook(id, con))
                return false;

            return DbContainer.Get().Delete<VocabularyEntity>(id, con) == 1;
        });
    }

    public static bool Update(VocabularyEntity entity)
    {
        var dbEngine = DbContainer.Get();
        return dbEngine.Executor.Execute(con =>
        {
            var existing = Get(entity.Id, con);
            if (existing == null) return false;

            var input = new InputValues();
            if (!string.IsNullOrEmpty(entity.Word) && entity.Word != existing.Word)
            {
                if (Exists(entity.Word, con)) return false;
                input.Add(VocabularyTable.Word, entity.Word);
            }
            if (entity.Phonetic != existing.Phonetic && !string.IsNullOrEmpty(entity.Phonetic))
                input.Add(VocabularyTable.Phonetic, entity.Phonetic);
            if (entity.PartOfSpeech != existing.PartOfSpeech)
                input.Add(VocabularyTable.PartOfSpeech, entity.PartOfSpeech);
            if(entity.Meaning != existing.Meaning && !string.IsNullOrEmpty(entity.Meaning))
                input.Add(VocabularyTable.Meaning, entity.Meaning);
            if (entity.Example != existing.Example && !string.IsNullOrEmpty(entity.Example))
                input.Add(VocabularyTable.Example, entity.Example);

            if (input.Items.Count < 1) return false;

            input.Add(VocabularyTable.UpdatedAt, DateTime.UtcNow);
            var where = new WhereConditions().Add(VocabularyTable.Id, entity.Id);
            return dbEngine.Update(VocabularyTable.TableName, input, where, con) == 1;
        });
    }

    public static VocabularyEntity Get(string id)
    {
        return Get(id, null);
    }

    public static List<VocabularyEntity> Search(string keyword, out int totalPages, out int totalCount, int page = 1, int size = 20)
    {
        var where = new WhereConditions()
            .Add(VocabularyTable.Word, keyword, WhereOperator.Like);
        var orderBy = new OrderByCondition(VocabularyTable.Word);

        return DbContainer.Get().PageSelect<VocabularyEntity>(
            where, orderBy,
            new PageParam { PageNumber = page, PageSize = size },
            out totalPages, out totalCount
        );
    }

    private static VocabularyEntity Get(string id, IDbConnection con)
    {
        return DbContainer.Get().SelectById<VocabularyEntity>(id, con);
    }

    private static bool Exists(string word, IDbConnection con)
    {
        var where = new WhereConditions().Add(VocabularyTable.Word, word);
        return DbContainer.Get().Exist(VocabularyTable.TableName, where, con);
    }
}