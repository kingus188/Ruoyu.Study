using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Qz.Infra.Database.Params;
using Ruoyu.Study.Library.Infra.Database.Entity;
using Ruoyu.Study.Library.Infra.Database.Table;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace Ruoyu.Study.Library.Domain;

public static class KnowledgeService
{
    public static Infra.Database.Entity.Knowledge GetDetail(string knowledgeId)
    {
        var db = DbContainer.Get();
        return db.Executor.Execute(con => GetDetail(db, con, knowledgeId));
    }

    public static Infra.Database.Entity.Knowledge GetDetail(DbEngine db, IDbConnection con, string knowledgeId)
    {
        var knowledge = db.SelectById<Infra.Database.Entity.Knowledge>(knowledgeId, con)
                         ?? throw new KeyNotFoundException("Knowledge not found");
        return knowledge;
    }

    public static List<Infra.Database.Entity.Knowledge> GetAllKnowledges(string parentId = null)
    {
        var db = DbContainer.Get();
        return db.Executor.Execute(con => GetAllKnowledges(db, con, parentId));
    }

    public static List<Infra.Database.Entity.Knowledge> GetAllKnowledges(DbEngine db, IDbConnection con, string parentId = null)
    {
        WhereConditions where = new WhereConditions();
        
        if (string.IsNullOrWhiteSpace(parentId))
        {
            where.Add(KnowledgeTable.ParentId, null, WhereOperator.IsNull);
        }
        else
        {
            where.Add(KnowledgeTable.ParentId, parentId);
        }

        var orderBy = new OrderByCondition(KnowledgeTable.Name);

        return db.Select<Infra.Database.Entity.Knowledge>(where, orderBy, null, con);
    }

    public static List<Infra.Database.Entity.Knowledge> GetByGradeAndSubject(int grade, int subject,
        int pageNumber, int pageSize, out int totalPages, out int totalCount)
    {
        var db = DbContainer.Get();
        return db.Executor.Execute(con => GetByGradeAndSubject(db, con, grade, subject, pageNumber, pageSize, out totalPages, out totalCount));
    }

    public static List<Infra.Database.Entity.Knowledge> GetByGradeAndSubject(DbEngine db, IDbConnection con, int grade, int subject,
        int pageNumber, int pageSize, out int totalPages, out int totalCount)
    {
        var where = new WhereConditions()
            .Add(KnowledgeTable.Grade, grade)
            .Add(KnowledgeTable.Subject, subject);

        var pageParam = new PageParam { PageNumber = pageNumber, PageSize = pageSize };
        return db.PageSelect<Infra.Database.Entity.Knowledge>(where, null, pageParam, out totalPages, out totalCount, con);
    }

    public static Result<Infra.Database.Entity.Knowledge> AddOrUpdate(Infra.Database.Entity.Knowledge knowledge)
    {
        var db = DbContainer.Get();
        return db.Executor.Transaction(tran =>
        {
            var existingKnowledge = FindExisting(db, tran, knowledge);
            return existingKnowledge == null
                ? Add(db, tran, knowledge)
                : Update(db, tran, existingKnowledge, knowledge);
        });
    }

    public static Result<bool> Delete(string knowledgeId)
    {
        var db = DbContainer.Get();
        return db.Executor.Transaction(tran =>
        {
            // 检查是否有子知识点
            var childKnowledges = db.Select<Infra.Database.Entity.Knowledge>(
                new WhereConditions().Add(KnowledgeTable.ParentId, knowledgeId), null, null, tran);
            
            if (childKnowledges.Any())
            {
                return Result<bool>.Fail("Cannot delete knowledge with child knowledges");
            }

            // 检查是否被题目引用
            // 这里需要检查QuestionKnowledge表，但暂时跳过
            // TODO: 实现检查题目知识点关联

            var where = new WhereConditions().Add(KnowledgeTable.Id, knowledgeId);
            var result = db.Delete(KnowledgeTable.TableName, where, null, tran);
            return result == 1
                ? Result<bool>.Ok(true)
                : Result<bool>.Fail("Delete knowledge failed");
        });
    }

    /**********************************************************************/

    private static Result<Infra.Database.Entity.Knowledge> Add(DbEngine db, IDbTransaction tran, 
        Infra.Database.Entity.Knowledge entity)
    {
        entity.Id = Guid.NewGuid().ToString();
        entity.CreatedAt = DateTime.UtcNow;
        entity.IsReferenced = false;

        return db.Insert(entity, null, tran) == 1
            ? Result<Infra.Database.Entity.Knowledge>.Ok(entity)
            : throw new Exception("Insert knowledge failed");
    }

    private static Result<Infra.Database.Entity.Knowledge> Update(DbEngine db, IDbTransaction tran,
        Infra.Database.Entity.Knowledge existing, Infra.Database.Entity.Knowledge entity)
    {
        var input = new InputValues();
        if (!string.IsNullOrWhiteSpace(entity.ParentId) && entity.ParentId != existing.ParentId)
        {
            input.Add(KnowledgeTable.ParentId, entity.ParentId);
        }
        if (!string.IsNullOrWhiteSpace(entity.Name) && entity.Name != existing.Name)
        {
            input.Add(KnowledgeTable.Name, entity.Name);
        }
        if (!string.IsNullOrWhiteSpace(entity.Description) && entity.Description != existing.Description)
        {
            input.Add(KnowledgeTable.Description, entity.Description);
        }
        if (!string.IsNullOrWhiteSpace(entity.CreatedBy) && entity.CreatedBy != existing.CreatedBy)
        {
            input.Add(KnowledgeTable.CreatedBy, entity.CreatedBy);
        }
        if (entity.IsReferenced != existing.IsReferenced)
        {
            input.Add(KnowledgeTable.IsReferenced, entity.IsReferenced);
        }
        if (entity.Subject != existing.Subject)
        {
            input.Add(KnowledgeTable.Subject, entity.Subject);
        }
        if (entity.Grade != existing.Grade)
        {
            input.Add(KnowledgeTable.Grade, entity.Grade);
        }
        if (!string.IsNullOrWhiteSpace(entity.UpdatedBy) && entity.UpdatedBy != existing.UpdatedBy)
        {
            input.Add(KnowledgeTable.UpdatedBy, entity.UpdatedBy);
        }

        if (input.Items.Count == 0)
        {
            return Result<Infra.Database.Entity.Knowledge>.Ok(entity);
        }
        input.Add(KnowledgeTable.UpdatedAt, DateTime.UtcNow);

        var where = new WhereConditions().Add(KnowledgeTable.Id, entity.Id);
        return db.Update(KnowledgeTable.TableName, input, where, null, tran) == 1
            ? Result<Infra.Database.Entity.Knowledge>.Ok(entity)
            : throw new Exception("Update knowledge failed");
    }

    private static Infra.Database.Entity.Knowledge FindExisting(DbEngine db, IDbTransaction tran, 
        Infra.Database.Entity.Knowledge entity)
    {
        if (!string.IsNullOrWhiteSpace(entity.Id))
        {
            return db.SelectById<Infra.Database.Entity.Knowledge>(entity.Id, null, tran);
        }

        return FindSameName(db, tran, entity.Name, entity.ParentId);
    }

    private static Infra.Database.Entity.Knowledge FindSameName(DbEngine db, IDbTransaction tran,
        string name, string parentId)
    {
        var where = new WhereConditions().Add(KnowledgeTable.Name, name);
        if (string.IsNullOrWhiteSpace(parentId))
        {
            where.Add(KnowledgeTable.ParentId, null, WhereOperator.IsNull);
        }
        else
        {
            where.Add(KnowledgeTable.ParentId, parentId);
        }

        return db.Select<Infra.Database.Entity.Knowledge>(where, null, null, tran).FirstOrDefault();
    }
}
