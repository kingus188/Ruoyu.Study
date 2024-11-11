using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Convert;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Entity.Study;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;
using System.Collections.Generic;
using System.Data;

namespace Ruoyu.Domain.Study;

public static class MistakeService
{
    public static bool Archived(this MistakeEntity self)
    {
        return !string.IsNullOrEmpty(self.LibraryId);
    }

    public static void Add(RuoyuStudentDbEngine dbEngine, 
        MistakeEntity entity)
    {
        dbEngine.Executor.Transaction(tran =>
        {
            entity.Id = dbEngine.GenerateUtcTimeId(MistakeTable.TableName, MistakeTable.Id, null, tran);
            dbEngine.Insert(entity, null, tran);
        });
    }

    public static bool Delete(RuoyuStudentDbEngine dbEngine, 
        string mistakeId)
    {
        return dbEngine.Executor.Transaction(tran =>
        {
            DbConverter.ToPrimaryKey<MistakeEntity>(mistakeId, out var tableName, out var where);
            var entity = dbEngine.First<MistakeEntity>(where, null, null, tran);
            if(entity == null || entity.Archived())
            {
                // 已归档数据不允许删除
                return false;
            }

            dbEngine.Delete(tableName, where, null, tran);
            return true;
        });
    }

    /// <summary>
    /// 获取单个学生的所有未同步到题库的错题记录
    /// </summary>
    /// <param name="dbEngine"></param>
    /// <returns></returns>
    public static List<MistakeEntity> GetAllUnarchivedMistake(RuoyuStudentDbEngine dbEngine)
    {
        var where = new WhereConditions();
        where.AddIsNull(MistakeTable.LibId);
        where.AddIsNull(MistakeTable.Comments);
        where.Add(MistakeTable.ReadyToLib, false);
        return dbEngine.Select<MistakeEntity>(where, null);
    }

    public static void AddReviewMistakeEntity(RuoyuStudyDbEngine dbEngine, IDbTransaction tran, 
        ReviewMistakeEntity entity)
    {
        entity.Id = Guid.NewGuid().ToString();
        dbEngine.Insert(entity, null, tran);
    }
}