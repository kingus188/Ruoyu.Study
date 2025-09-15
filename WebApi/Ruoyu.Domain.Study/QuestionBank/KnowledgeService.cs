using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Qz.Infra.Database.Params;
using Ruoyu.Infrastructure.Study.Database.Entity.Study;
using Ruoyu.Infrastructure.Study.Database.Tables.Study;
using System;
using System.Collections.Generic;

namespace Ruoyu.Domain.Study.QuestionBank;

public static class KnowledgeService
{
    public static bool Add(KnowledgeEntity entity, string userId, out bool isDuplicate)
    {
        var dbEngine = DbContainer.Get();
        isDuplicate = Exist(dbEngine, entity.Name);
        if (isDuplicate)
        {
            return false;
        }

        entity.Id = Guid.NewGuid().ToString();
        entity.CreatedBy = userId;
        entity.CreatedAt = DateTime.UtcNow;
        return dbEngine.Insert(entity) == 1;
    }

    public static bool Delete(string id, out bool isReferenced)
    {
        isReferenced = false;

        var dbEngine = DbContainer.Get();
        var existedEntity = Get(dbEngine, id);
        if(existedEntity == null)
        {
            return false;
        }
        isReferenced = existedEntity.IsReferenced;
        if(isReferenced)
        {
            return false;
        }

        return dbEngine.Delete<KnowledgeEntity>(existedEntity.Id) == 1;
    }

    public static bool Update(KnowledgeEntity entity, string userId, out bool isReferenced)
    {
        isReferenced = false;

        var dbEngine = DbContainer.Get();
        var existedEntity = Get(dbEngine, entity.Id);
        if (existedEntity == null)
        {
            return false;
        }
        isReferenced = existedEntity.IsReferenced;
        if (isReferenced)
        {
            return false;
        }

        var input = new InputValues();
        if(entity.ParentId != existedEntity.ParentId)
        {
            input.Add(KnowledgeTable.ParentId, entity.ParentId);
        }
        if (!string.IsNullOrEmpty(entity.Name) && entity.Name != existedEntity.Name)
        {
            input.Add(KnowledgeTable.Name, entity.Name); 
        }
        if(entity.Description != existedEntity.Description)
        {
            input.Add(KnowledgeTable.Description, entity.Description);
        }
        if(entity.Subject != existedEntity.Subject)
        {
            input.Add(KnowledgeTable.Subject, entity.Subject);
        }
        if (entity.Grade != existedEntity.Grade)
        {
            input.Add(KnowledgeTable.Grade, entity.Grade);
        }
        if(input.Items.Count < 1)
        {
            return false;
        }

        input.Add(KnowledgeTable.UpdatedBy, userId);
        input.Add(KnowledgeTable.UpdatedAt, DateTime.UtcNow);
        var where = new WhereConditions();
        where.Add(KnowledgeTable.Id, entity.Id);
        return dbEngine.Update(KnowledgeTable.TableName, input, where) == 1;
    }

    public static KnowledgeEntity Get(DbEngine dbEngine, string id)
    {
        return dbEngine.SelectById<KnowledgeEntity>(id);
    }

    public static List<KnowledgeEntity> Get(DbEngine dbEngine, List<string> ids)
    {
        return dbEngine.Select<KnowledgeEntity>(new WhereConditions().In(KnowledgeTable.Id, ids), null);
    }

    public static bool Exist(DbEngine dbEngine, string name)
    {
        var where = new WhereConditions();
        where.Add(KnowledgeTable.Name, name);
        return dbEngine.Exist(KnowledgeTable.TableName, where);
    }

    public static List<KnowledgeEntity> GetLike(string name)
    {
        var where = new WhereConditions();
        where.Add(KnowledgeTable.Name, name, WhereOperator.Like);
        return DbContainer.Get().Select<KnowledgeEntity>(where, null);
    }

    public static List<KnowledgeEntity> GetChildren(string id)
    {
        var where = new WhereConditions();
        where.Add(KnowledgeTable.ParentId, id);
        return DbContainer.Get().Select<KnowledgeEntity>(where, null);
    }

    public static List<KnowledgeEntity> GetAll(int pageNumber, int pageSize, out int totalPages, out int totalCount)
    {
        var where = new WhereConditions()
            .IsNull(KnowledgeTable.ParentId);
        var pageParam = new PageParam { PageNumber = pageNumber, PageSize = pageSize };
        return DbContainer.Get().PageSelect<KnowledgeEntity>(where, null, pageParam, out totalPages, out totalCount);
    }

    public static List<KnowledgeEntity> GetByGradeAndSubject(string grade, string subject,
        int pageNumber, int pageSize, out int totalPages, out int totalCount)
    {
        if (string.IsNullOrWhiteSpace(grade) && string.IsNullOrWhiteSpace(subject))
        {
            return GetAll(pageNumber, pageSize, out totalPages, out totalCount);
        }

        var where = new WhereConditions();
        if (!string.IsNullOrWhiteSpace(grade))
        {
            where.Add(KnowledgeTable.Grade, grade);
        }
        if (!string.IsNullOrWhiteSpace(subject))
        {
            where.Add(KnowledgeTable.Subject, subject);
        }
        var pageParam = new PageParam { PageNumber = pageNumber, PageSize = pageSize };
        return DbContainer.Get().PageSelect<KnowledgeEntity>(where, null, pageParam, out totalPages, out totalCount);
    }
}