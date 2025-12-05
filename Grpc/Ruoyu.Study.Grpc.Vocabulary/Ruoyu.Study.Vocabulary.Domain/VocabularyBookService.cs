using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Convert;
using Qz.Infra.Database.Input;
using Qz.Infra.Database.Params;
using Ruoyu.Study.Vocabulary.Infra.Database.Entity;
using Ruoyu.Study.Vocabulary.Infra.Database.Table;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace Ruoyu.Study.Vocabulary.Domain;

public static class VocabularyBookService
{
    /// <summary>
    /// 新增单词本
    /// </summary>
    public static Result<VocabularyBook> Add(VocabularyBook entity)
    {
        var db = DbContainer.Get();
        return db.Executor.Execute(con =>
        {
            if (Exists(entity.BookName, con, null))
                return Result<VocabularyBook>.Fail("Book name already exists");

            entity.Id = Guid.NewGuid().ToString();
            entity.CreatedAt = DateTime.UtcNow;
            entity.UpdatedAt = entity.CreatedAt;

            return db.Insert(entity, con) == 1
                ? Result<VocabularyBook>.Ok(entity)
                : Result<VocabularyBook>.Fail("Database insert failed");
        });
    }

    /// <summary>
    /// 更新单词本（仅更新非空且已变化的字段，不允许改名冲突）
    /// </summary>
    public static Result<VocabularyBook> Update(VocabularyBook entity)
    {
        var db = DbContainer.Get();
        return db.Executor.Execute(con =>
        {
            var existing = Get(entity.Id, con, null);
            if (existing == null)
                return Result<VocabularyBook>.Fail("Book not found");

            // 书名如果被修改，检查重名
            if (!string.IsNullOrWhiteSpace(entity.BookName) &&
                !string.Equals(entity.BookName, existing.BookName, StringComparison.OrdinalIgnoreCase))
            {
                if (Exists(entity.BookName, con, null))
                    return Result<VocabularyBook>.Fail("Book name already exists");
            }

            var input = new InputValues();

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

            if (input.Items.Count == 0)
                return Result<VocabularyBook>.Fail("No changes detected");

            input.Add(VocabularyBookTable.UpdatedAt, DateTime.UtcNow);
            var where = new WhereConditions().Add(VocabularyBookTable.Id, entity.Id);

            return db.Update(VocabularyBookTable.TableName, input, where, con) == 1
                ? Result<VocabularyBook>.Ok(entity)
                : Result<VocabularyBook>.Fail("Database update failed");
        });
    }

    /// <summary>
    /// 根据主键查询
    /// </summary>
    public static VocabularyBook Get(string id)
        => Get(id, null, null);

    /// <summary>
    /// 关键字分页搜索
    /// </summary>
    public static List<VocabularyBook> Search(string keyword,
        out int totalPages, out int totalCount,
        int page = 1, int size = 20)
    {
        WhereConditions where = null;
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            where = new WhereConditions()
            .Add(VocabularyBookTable.BookName, keyword, WhereOperator.Like);
        }

        var orderBy = new OrderByCondition(VocabularyBookTable.DisplayOrder);
        orderBy.Add(VocabularyBookTable.BookName);

        return DbContainer.Get().PageSelect<VocabularyBook>(
                              where, orderBy,
                              new PageParam { PageNumber = page, PageSize = size },
                              out totalPages, out totalCount);
    }

    /// <summary>
    /// 按分类及年级（可选）查询
    /// </summary>
    public static List<VocabularyBook> GetByCategory(string category,
        string grade = null)
    {
        var where = new WhereConditions()
                    .Add(VocabularyBookTable.Category, category);

        if (!string.IsNullOrWhiteSpace(grade))
            where.Add(VocabularyBookTable.Grade, grade);

        return DbContainer.Get().Select<VocabularyBook>(where, null);
    }

    public static List<VocabularyBook> GetAll()
    {
        return DbContainer.Get().Select<VocabularyBook>(null, null);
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
        columns.AddSelect(VocabularyBookTable.Category, null, null, null, true);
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
        columns.AddSelect(VocabularyBookTable.EducationLevel, null, null, null, true);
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
        columns.AddSelect(VocabularyBookTable.Grade, null, null, null, true);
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
        columns.AddSelect(VocabularyBookTable.Grade, null, null, null, true);
        return db.Select(p => p[0].ToString(), VocabularyBookTable.TableName, where, orderBy, columns);
    }

    public static List<Infra.Database.Entity.Vocabulary> GetWords(string id)
    {
        var join = new JoinConditions(VocabularyTable.TableName, VocabularyTable.Id,
            VocabularyMeaningTable.TableName, VocabularyMeaningTable.VocabularyId);
        var where = new WhereConditions().Add(VocabularyMeaningTable.BookId, id);
        var orderBy = new OrderByCondition(VocabularyTable.Word);

        var db = DbContainer.Get();
        var words = db.Select(DbConverter.ToEntity<Infra.Database.Entity.Vocabulary>,
            join.GetTableName(db.Executor.SqlBuilder), where, orderBy);

        return words.GroupBy(v => v.Word).Select(g => g.First()).ToList();
    }

    /// <summary>
    /// 删除单词本
    /// </summary>
    public static Result<bool> Delete(string id)
    {
        var db = DbContainer.Get();
        return db.Executor.Transaction(tran =>
        {
            // 检查单词本是否存在
            if (Get(id, null, tran) == null)
                return Result<bool>.Fail("Book not found");

            // 1. 获取当前单词本下所有的单词释义记录
            var meaningWhere = new WhereConditions().Add(VocabularyMeaningTable.BookId, id);
            var meanings = db.Select<VocabularyMeaning>(meaningWhere, null, null, tran);

            // 2. 删除当前单词本下的所有单词释义
            db.Delete(VocabularyMeaningTable.TableName, meaningWhere, null, tran);

            // 3. 收集当前单词本中出现的所有单词ID
            var vocabularyIds = meanings.Select(m => m.VocabularyId).Distinct().ToList();

            // 4. 对于每个单词，检查是否还有其他单词本引用
            foreach (var vocabId in vocabularyIds)
            {
                // 检查这个单词是否还有其他单词本引用
                var otherMeaningWhere = new WhereConditions()
                    .Add(VocabularyMeaningTable.VocabularyId, vocabId)
                    .Add(VocabularyMeaningTable.BookId, id, WhereOperator.NotEqual);
                
                // 如果没有其他引用，则删除这个单词
                if (!db.Exist(VocabularyMeaningTable.TableName, otherMeaningWhere, null, tran))
                {
                    var vocabWhere = new WhereConditions().Add(VocabularyTable.Id, vocabId);
                    db.Delete(VocabularyTable.TableName, vocabWhere, null, tran);
                }
            }

            // 5. 最后删除单词本
            var bookWhere = new WhereConditions().Add(VocabularyBookTable.Id, id);
            var deleteCount = db.Delete(VocabularyBookTable.TableName, bookWhere, null, tran);

            return deleteCount == 1
                ? Result<bool>.Ok(true)
                : Result<bool>.Fail("Database delete failed");
        });
    }

    /**********************************************************/

    private static VocabularyBook Get(string id, IDbConnection con, IDbTransaction tran)
        => DbContainer.Get().SelectById<VocabularyBook>(id, con, tran);

    private static bool Exists(string bookName, IDbConnection con, IDbTransaction tran)
    {
        var where = new WhereConditions()
                    .Add(VocabularyBookTable.BookName, bookName);
        return DbContainer.Get().Exist(VocabularyBookTable.TableName, where, con, tran);
    }
}