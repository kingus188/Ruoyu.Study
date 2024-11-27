using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Qz.Infra.Database.Params;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace Ruoyu.Domain.Study;

public static partial class MistakeService
{
    public static bool Archived(this MistakeEntity self)
    {
        return !string.IsNullOrEmpty(self.LibraryId) || self.ReadyToLib;
    }

    public static void Add(StudentDbEngine dbEngine, 
        MistakeEntity entity)
    {
        dbEngine.Executor.Transaction(tran =>
        {
            entity.Id = dbEngine.GenerateUtcTimeId(MistakeTable.TableName, MistakeTable.Id, null, tran);
            dbEngine.Insert(entity, null, tran);
        });
    }

    public static bool Delete(StudentDbEngine dbEngine, 
        string mistakeId)
    {
        return dbEngine.Executor.Execute(con =>
        {
            var where = WhereConditions.Create<MistakeEntity>(mistakeId, out var tableName);
            var entity = dbEngine.Select<MistakeEntity>(where, null, con).FirstOrDefault();
            if(entity == null)
            {
                return true;
            }
            if(entity.Archived())
            {
                // 已归档数据不允许删除
                return false;
            }

            dbEngine.Delete(tableName, where, con);
            return true;
        });
    }

    public static bool Update(StudentDbEngine dbEngine, 
        MistakeEntity updateEntity)
    {
        return dbEngine.Executor.Execute(con =>
        {
            var where = WhereConditions.Create<MistakeEntity>(updateEntity.Id, out var tableName);
            var existMistake = dbEngine.Select<MistakeEntity>(where, null, con).FirstOrDefault();
            if (existMistake == null)
            {
                return true;
            }
            if (existMistake.Archived())
            {
                // 已归档数据不允许更新
                return false;
            }

            var input = new InputValues();
            if(updateEntity.Subject > 0) input.Add(MistakeTable.Subject, updateEntity.Subject);
            if(updateEntity.Grade > 0) input.Add(MistakeTable.Grade, updateEntity.Grade);
            if(updateEntity.Date > DateTime.MinValue) input.Add(MistakeTable.Date, updateEntity.Date);
            if(updateEntity.Source is { Length: > 0 }) input.Add(MistakeTable.Source, updateEntity.Source);

            if(input.Items.Count > 0)
            {
                input.AddNull(MistakeTable.Comments); // 更新字段后重置备注
                dbEngine.Update(tableName, input, where, con);
                return true;
            }
            return false;
        });
    }

    public static string GenerateRedoTask(StudentDbEngine dbEngine, 
        int subject, int grade, int count = 10)
    {
        return dbEngine.Executor.Transaction(tran =>
        {
            // 首先应该找完全没有做过的
            var mistakes = GetNeverRedoMistakeLibraryIdList(dbEngine, null, tran);
            // 其次应该找做过但是错误率都还比较高的  正确次数/重做次数
            if(mistakes.Count < count)
            {

            }
            // 较长时间没有重做并且重做次数小于5次的  取最近的重做时间  
            if (mistakes.Count < count)
            {

            }

            if(mistakes.Count <= 0)
            {
                // 暂时没有任何可重做错题
                return string.Empty;
            }

            return AddRedoTask(mistakes, dbEngine, tran);
        });
    }

    public static string GenerateRedoTask(StudentDbEngine dbEngine, 
        List<string> mistakes)
    {
        return dbEngine.Executor.Transaction(tran =>
        {
            // TODO: 检查这些mistake是不是都属于这个stu
            var libIdList = GetLibraryIdByMistake(mistakes, dbEngine, null, tran);

            return AddRedoTask(mistakes, dbEngine, tran);
        });
    }

    private static List<string> GetNeverRedoMistakeLibraryIdList(
        StudentDbEngine dbEngine, IDbConnection con = null, IDbTransaction tran = null)
    {
        var join = new JoinConditions(MistakeTable.TableName, MistakeTable.LibId,
            RedoTaskTable.TableName, RedoTaskTable.LibraryId, JoinType.Left);
        var where = new WhereConditions();
        where.AddIsNull(MistakeTable.LibId, false);
        where.AddIsNull(RedoTaskTable.AssignedDate);
        var orderBy = new OrderByCondition(MistakeTable.Date);
        var columns = new ColumnParam();
        columns.AddSelect(MistakeTable.LibId);
        return dbEngine.Select(rec => rec[0].ToString(), join, where, orderBy, columns, con, tran);
    }

    private static List<string> GetLibraryIdByMistake(List<string> mistakes, 
        StudentDbEngine dbEngine, IDbConnection con = null, IDbTransaction tran = null)
    {
        return new List<string>();
    }

    private static string AddRedoTask(List<string> libraryIdList, 
        StudentDbEngine dbEngine, IDbTransaction tran)
    {
        var taskId = Guid.NewGuid().ToString();

        var redoId = dbEngine.GenerateId<long>(RedoTaskTable.TableName, RedoTaskTable.Id, currentId =>
        {
            if (currentId <= 0)
            {
                return long.Parse(DateTime.UtcNow.ToString("yyMMddHHmm")) * 100;
            }
            return currentId + 100;
        }, null, tran);

        var list = new List<TaskEntity>();
        var now = DateTime.UtcNow;
        foreach (var libraryId in libraryIdList)
        {
            var redoEntity = new TaskEntity
            {
                Id = redoId.ToString(),
                TaskId = taskId,
                LibraryId = libraryId,
                AssignedDate = now
            };
            redoId++;
            list.Add(redoEntity);
        }
        dbEngine.Insert(list, 10, null, tran);

        return taskId;
    }
}