using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Params;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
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
        return dbEngine.Executor.Transaction(tran =>
        {
            var where = WhereConditions.Create<MistakeEntity>(mistakeId, out var tableName);
            var entity = dbEngine.Select<MistakeEntity>(where, null, null, tran).FirstOrDefault();
            if(entity == null)
            {
                return true;
            }

            if(entity.Archived())
            {
                // 已归档数据不允许删除
                return false;
            }

            dbEngine.Delete(tableName, where, null, tran);
            return true;
        });
    }

    public static bool Update(StudentDbEngine dbEngine, 
        MistakeEntity entity)
    {
        // 只更新图片，学科，时间，已归档数据不允许更新
        return true;
    }

    public static string GenerateRedoTask(StudentDbEngine dbEngine, 
        int subject, int grade, int count = 10)
    {
        return dbEngine.Executor.Transaction(tran =>
        {
            // 首先应该找完全没有做过的
            var mistakes = NeverRedoMistake(dbEngine, tran.Connection);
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

    private static List<string> NeverRedoMistake(StudentDbEngine dbEngine, IDbConnection con)
    {
        var join = new JoinConditions(MistakeTable.TableName, MistakeTable.Id,
            RedoTaskTable.TableName, RedoTaskTable.MistakeId, JoinType.Left);
        var where = new WhereConditions();
        where.AddIsNull(RedoTaskTable.AssignedDate);
        var orderBy = new OrderByCondition(MistakeTable.Date);
        var columns = new ColumnParam();
        columns.AddSelect(MistakeTable.Id);
        return dbEngine.Select(rec => rec[0].ToString(), join, where, orderBy, columns, con);
    }

    private static string AddRedoTask(List<string> mistakes, StudentDbEngine dbEngine, IDbTransaction tran)
    {
        return string.Empty;
    }
}