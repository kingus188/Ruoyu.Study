using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Qz.Infra.Database.Params;
using Ruoyu.Study.Library.Infra.Database.Entity;
using Ruoyu.Study.Library.Infra.Database.Table;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Ruoyu.Study.Library.Domain;

public static class KnowledgeService
{
    public static bool Add(Infra.Database.Entity.Knowledge entity, string userId, out bool isDuplicate)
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

        return dbEngine.Delete<Infra.Database.Entity.Knowledge>(existedEntity.Id) == 1;
    }

    public static bool Update(Infra.Database.Entity.Knowledge entity, string userId, out bool isReferenced)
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

    public static Infra.Database.Entity.Knowledge Get(DbEngine dbEngine, string id)
    {
        return dbEngine.SelectById<Infra.Database.Entity.Knowledge>(id);
    }

    public static List<Infra.Database.Entity.Knowledge> Get(DbEngine dbEngine, List<string> ids)
    {
        return dbEngine.Select<Infra.Database.Entity.Knowledge>(new WhereConditions().In(KnowledgeTable.Id, ids), null);
    }

    public static bool Exist(DbEngine dbEngine, string name)
    {
        var where = new WhereConditions();
        where.Add(KnowledgeTable.Name, name);
        return dbEngine.Exist(KnowledgeTable.TableName, where);
    }

    public static List<Infra.Database.Entity.Knowledge> GetLike(string name)
    {
        var where = new WhereConditions();
        where.Add(KnowledgeTable.Name, name, WhereOperator.Like);
        return DbContainer.Get().Select<Infra.Database.Entity.Knowledge>(where, null);
    }

    public static List<Infra.Database.Entity.Knowledge> GetChildren(string id)
    {
        var where = new WhereConditions();
        where.Add(KnowledgeTable.ParentId, id);
        return DbContainer.Get().Select<Infra.Database.Entity.Knowledge>(where, null);
    }

    public static List<Infra.Database.Entity.Knowledge> GetAll(int pageNumber, int pageSize, out int totalPages, out int totalCount)
    {
        var pageParam = new PageParam { PageNumber = pageNumber, PageSize = pageSize };
        return DbContainer.Get().PageSelect<Infra.Database.Entity.Knowledge>(null, null, pageParam, out totalPages, out totalCount);
    }

    public static List<Infra.Database.Entity.Knowledge> GetByGradeAndSubject(int grade, int subject,
        int pageNumber, int pageSize, out int totalPages, out int totalCount)
    {
        var where = new WhereConditions()
            .Add(KnowledgeTable.Grade, grade)
            .Add(KnowledgeTable.Subject, subject);

        var pageParam = new PageParam { PageNumber = pageNumber, PageSize = pageSize };
        return DbContainer.Get().PageSelect<Infra.Database.Entity.Knowledge>(where, null, pageParam, out totalPages, out totalCount);
    }

}
