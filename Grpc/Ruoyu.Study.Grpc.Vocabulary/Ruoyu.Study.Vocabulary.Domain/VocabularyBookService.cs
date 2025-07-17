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
        if (entity.Category.HasValue)
        {
            var categoryValue = (BookCategory)entity.Category.Value;
            if (!Enum.IsDefined(typeof(BookCategory), categoryValue))
            {
                throw new ArgumentException($"Invalid category value: {entity.Category.Value}");
            }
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
        if (entity.Category.HasValue)
        {
            var categoryValue = (BookCategory)entity.Category.Value;
            if (!Enum.IsDefined(typeof(BookCategory), categoryValue))
            {
                throw new ArgumentException($"Invalid category value: {entity.Category.Value}");
            }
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

    public static List<VocabularyBookEntity> GetByCategory(short category, int? grade = null)
    {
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

public enum BookCategory
{
    // 小学分类
    PrimarySchool = 1,

    // 初中分类
    JuniorHigh = 2,

    // 高中分类
    SeniorHigh = 3,

    // 大学四级
    CET4 = 4,

    // 大学六级
    CET6 = 5,

    // 专业英语
    Professional = 6,

    // 研究生
    Postgraduate = 7,

    // 商务英语
    BusinessEnglish = 8,

    // 日常口语
    DailyConversation = 9,

    // 旅行英语
    TravelEnglish = 10,

    // 儿童英语
    KidsEnglish = 11
}