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
    /// <summary>
    /// 新增单词本
    /// </summary>
    public static bool Add(VocabularyBookEntity entity, out bool isDuplicate)
    {
        var db = DbContainer.Get();
        using var con = db.Executor.GetConnection();
        try
        {
            con.Open();

            isDuplicate = Exists(entity.BookName, con);
            if (isDuplicate) return false;

            entity.Id = Guid.NewGuid().ToString();
            entity.CreatedAt = DateTime.UtcNow;
            entity.UpdatedAt = entity.CreatedAt;

            return db.Insert(entity, con) == 1;
        }
        finally
        {
            con.Close();
        }
    }

    /// <summary>
    /// 更新单词本（仅更新非空且已变化的字段，不允许改名冲突）
    /// </summary>
    public static bool Update(VocabularyBookEntity entity)
    {
        var db = DbContainer.Get();
        return db.Executor.Execute(con =>
        {
            var existing = Get(entity.Id, con);
            if (existing == null) return false;

            // 书名如果被修改，检查重名
            if (!string.IsNullOrWhiteSpace(entity.BookName) &&
                !string.Equals(entity.BookName, existing.BookName, StringComparison.OrdinalIgnoreCase))
            {
                if (Exists(entity.BookName, con)) return false;
            }

            var input = new InputValues();

            // 逐字段比对，仅当“非空/非默认值”且“不同”时才加入更新
            if (!string.IsNullOrWhiteSpace(entity.BookName) && entity.BookName != existing.BookName)
                input.Add(VocabularyBookTable.BookName, entity.BookName);

            if (!string.IsNullOrWhiteSpace(entity.Description) && entity.Description != existing.Description)
                input.Add(VocabularyBookTable.Description, entity.Description);

            if (!string.IsNullOrWhiteSpace(entity.Publisher) && entity.Publisher != existing.Publisher)
                input.Add(VocabularyBookTable.Publisher, entity.Publisher);

            if (!string.IsNullOrWhiteSpace(entity.EducationLevel) && entity.EducationLevel != existing.EducationLevel)
                input.Add(VocabularyBookTable.EducationLevel, entity.EducationLevel);

            if (!string.IsNullOrWhiteSpace(entity.Grade) && entity.Grade != existing.Grade)
                input.Add(VocabularyBookTable.Grade, entity.Grade);

            if (!string.IsNullOrWhiteSpace(entity.Category) && entity.Category != existing.Category)
                input.Add(VocabularyBookTable.Category, entity.Category);

            if (entity.DisplayOrder != existing.DisplayOrder)
                input.Add(VocabularyBookTable.DisplayOrder, entity.DisplayOrder);

            if (entity.Status != existing.Status)
                input.Add(VocabularyBookTable.Status, entity.Status);

            if (!string.IsNullOrWhiteSpace(entity.IconUrl) && entity.IconUrl != existing.IconUrl)
                input.Add(VocabularyBookTable.IconUrl, entity.IconUrl);

            if (input.Items.Count == 0) return false;   // 没有任何可更新的字段

            input.Add(VocabularyBookTable.UpdatedAt, DateTime.UtcNow);
            var where = new WhereConditions().Add(VocabularyBookTable.Id, entity.Id);
            return db.Update(VocabularyBookTable.TableName, input, where, con) == 1;
        });
    }

    /// <summary>
    /// 根据主键查询
    /// </summary>
    public static VocabularyBookEntity Get(string id)
        => Get(id, null);

    /// <summary>
    /// 关键字分页搜索
    /// </summary>
    public static List<VocabularyBookEntity> Search(
        string keyword,
        out int totalPages,
        out int totalCount,
        int page = 1,
        int size = 20)
    {
        var where = new WhereConditions()
            .Add(VocabularyBookTable.BookName, keyword, WhereOperator.Like);

        var orderBy = new OrderByCondition(VocabularyBookTable.DisplayOrder);
        orderBy.Add(VocabularyBookTable.BookName);

        return DbContainer.Get().PageSelect<VocabularyBookEntity>(
                              where, orderBy,
                              new PageParam { PageNumber = page, PageSize = size },
                              out totalPages, out totalCount);
    }

    /// <summary>
    /// 按分类及年级（可选）查询
    /// </summary>
    public static List<VocabularyBookEntity> GetByCategory(
        string category,
        string grade = null)
    {
        var where = new WhereConditions()
                    .Add(VocabularyBookTable.Category, category);

        if (!string.IsNullOrWhiteSpace(grade))
            where.Add(VocabularyBookTable.Grade, grade);

        return DbContainer.Get().Select<VocabularyBookEntity>(where, null);
    }

    /// <summary>
    /// 所有已使用的分类标签（去重、排序）
    /// </summary>
    public static List<string> GetAllCategories()
    {
        var db = DbContainer.Get();
        var where = new WhereConditions().IsNotNull(VocabularyBookTable.Category);
        var orderBy = new OrderByCondition(VocabularyBookTable.Category);
        var columns = new ColumnParam();
        columns.AddSelect(VocabularyBookTable.Category);
        columns.AddGroupBy(VocabularyBookTable.Category);
        return db.Select(p => p[0].ToString(), VocabularyBookTable.TableName, where, orderBy, columns);
    }

    /// <summary>
    /// 所有已使用的教育阶段（去重、排序）
    /// </summary>
    public static List<string> GetAllEducationLevels()
    {
        var db = DbContainer.Get();
        var where = new WhereConditions().IsNotNull(VocabularyBookTable.EducationLevel);
        var orderBy = new OrderByCondition(VocabularyBookTable.EducationLevel);
        var columns = new ColumnParam();
        columns.AddSelect(VocabularyBookTable.EducationLevel);
        columns.AddGroupBy(VocabularyBookTable.EducationLevel);
        return db.Select(p => p[0].ToString(), VocabularyBookTable.TableName, where, orderBy, columns);
    }

    /// <summary>
    /// 所有已使用的年级（全局去重、排序）
    /// </summary>
    public static List<string> GetAllGrades()
    {
        var db = DbContainer.Get();
        var where = new WhereConditions().IsNotNull(VocabularyBookTable.Grade);
        var orderBy = new OrderByCondition(VocabularyBookTable.Grade);
        var columns = new ColumnParam();
        columns.AddSelect(VocabularyBookTable.Grade);
        columns.AddGroupBy(VocabularyBookTable.Grade);
        return db.Select(p => p[0].ToString(), VocabularyBookTable.TableName, where, orderBy, columns);
    }

    /// <summary>
    /// 按教育阶段聚合的年级（去重、排序）
    /// </summary>
    public static List<string> GetGradesByEducationLevel(string educationLevel)
    {
        var db = DbContainer.Get();
        var where = new WhereConditions().IsNotNull(VocabularyBookTable.Grade);
        where.Add(VocabularyBookTable.EducationLevel, educationLevel);
        var orderBy = new OrderByCondition(VocabularyBookTable.Grade);
        var columns = new ColumnParam();
        columns.AddSelect(VocabularyBookTable.Grade);
        columns.AddGroupBy(VocabularyBookTable.Grade);
        return db.Select(p => p[0].ToString(), VocabularyBookTable.TableName, where, orderBy, columns);
    }

    private static VocabularyBookEntity Get(string id, IDbConnection con)
        => DbContainer.Get().SelectById<VocabularyBookEntity>(id, con);

    private static bool Exists(string bookName, IDbConnection con)
    {
        var where = new WhereConditions()
                    .Add(VocabularyBookTable.BookName, bookName);
        return DbContainer.Get().Exist(VocabularyBookTable.TableName, where, con);
    }
}