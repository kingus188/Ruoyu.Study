using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Ruoyu.Infrastructure.Study.Database.Entity.Study;
using Ruoyu.Infrastructure.Study.Database.Tables.Study;
using System.Collections.Generic;

namespace Ruoyu.Domain.Study;

public static class KnowledgeService
{
    public static bool Exist(DbEngine dbEngine, string name)
    {
        var where = new WhereConditions();
        where.Add(KnowledgeTable.Name, name);
        return dbEngine.Exist(KnowledgeTable.TableName, where);
    }

    public static bool Add(KnowledgeEntity entity)
    {
        var dbEngine = DbContainer.Get();
        if (Exist(dbEngine, entity.Name))
        {
            return false;
        }

        return dbEngine.Insert(entity) == 1;
    }

    public static List<KnowledgeEntity> GetLike(string name)
    {
        var where = new WhereConditions();
        where.Add(KnowledgeTable.Name, name, WhereOperator.Like);
        return DbContainer.Get().Select<KnowledgeEntity>(where, null);
    }
}