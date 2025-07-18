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

public static class VocabularyBookService
{
    public static bool Add(VocabularyBookEntity entity, out bool isDuplicate)
    {
        if (!VocabularyBookCategories.IsValidCategory(entity.Category))
        {
            throw new ArgumentException($"Invalid category value: {entity.Category}");
        }

        var dbEngine = DbContainer.Get();
        using var con = dbEngine.Executor.GetConnection();
        try
        {
            con.Open();
            isDuplicate = Exists(entity.BookName, con);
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
            if (VocabularyBookEntryService.HasEntries(id, con))
                return false;

            return DbContainer.Get().Delete<VocabularyBookEntity>(id, con) == 1;
        });
    }

    public static bool Update(VocabularyBookEntity entity)
    {
        if (!VocabularyBookCategories.IsValidCategory(entity.Category))
        {
            throw new ArgumentException($"Invalid category value: {entity.Category}");
        }

        var dbEngine = DbContainer.Get();
        return dbEngine.Executor.Execute(con =>
        {
            var existing = Get(entity.Id, con);
            if (existing == null) return false;

            var input = new InputValues();
            if (!string.IsNullOrEmpty(entity.BookName) && entity.BookName != existing.BookName)
            {
                if (Exists(entity.BookName, con)) return false;
                input.Add(VocabularyBookTable.BookName, entity.BookName);
            }
            if (entity.Description != existing.Description && !string.IsNullOrEmpty(entity.Description))
                input.Add(VocabularyBookTable.Description, entity.Description);
            if (entity.Category != existing.Category)
                input.Add(VocabularyBookTable.Category, entity.Category);
            if (entity.EducationLevel != existing.EducationLevel)
                input.Add(VocabularyBookTable.EducationLevel, entity.EducationLevel);
            if (entity.Grade != existing.Grade)
                input.Add(VocabularyBookTable.Grade, entity.Grade);

            if (input.Items.Count == 0) return false;

            input.Add(VocabularyBookTable.UpdatedAt, DateTime.UtcNow);
            var where = new WhereConditions().Add(VocabularyBookTable.Id, entity.Id);
            return dbEngine.Update(VocabularyBookTable.TableName, input, where, con) == 1;
        });
    }

    public static VocabularyBookEntity Get(string id)
    {
        return Get(id, null);
    }

    public static List<VocabularyBookEntity> Search(string keyword, out int totalPages, out int totalCount, int page = 1, int size = 20)
    {
        var where = new WhereConditions()
            .Add(VocabularyBookTable.BookName, keyword, WhereOperator.Like);
        var orderBy = new OrderByCondition(VocabularyBookTable.BookName);

        return DbContainer.Get().PageSelect<VocabularyBookEntity>(
            where, orderBy,
            new PageParam { PageNumber = page, PageSize = size },
            out totalPages, out totalCount
        );
    }

    public static List<VocabularyBookEntity> GetByCategory(int category, int? grade = null)
    {
        if (!VocabularyBookCategories.IsValidCategory(category))
        {
            throw new ArgumentException($"Invalid category value: {category}");
        }

        var where = new WhereConditions().Add(VocabularyBookTable.Category, category);
        if (grade.HasValue) where.Add(VocabularyBookTable.Grade, grade.Value);
        return DbContainer.Get().Select<VocabularyBookEntity>(where, null);
    }

    private static VocabularyBookEntity Get(string id, IDbConnection con)
    {
        return DbContainer.Get().SelectById<VocabularyBookEntity>(id, con);
    }

    private static bool Exists(string bookName, IDbConnection con)
    {
        var where = new WhereConditions().Add(VocabularyBookTable.BookName, bookName);
        return DbContainer.Get().Exist(VocabularyBookTable.TableName, where, con);
    }
}