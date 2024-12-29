using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Params;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace Ruoyu.Domain.Study;

partial class MistakeService
{
    public static List<string> GetLibraryIdList(StudentDbEngine dbEngine, IDbTransaction tran,
        int subject, int grade, int count)
    {
        if (count <= 0) count = 10;
        if (count > 50) count = 50;
        // 首先应该找完全没有做过的
        var libIdList = GetLibListByNeverRedoMistake(dbEngine, tran, subject, grade);
        // 其次应该找做过但是错误率都还比较高的  正确次数/重做次数
        if (libIdList.Count < count)
        {

        }
        // 较长时间没有重做并且重做次数小于5次的  取最近的重做时间  
        if (libIdList.Count < count)
        {

        }

        return libIdList;
    }

    public static List<string> GetLibraryIdByMistake(StudentDbEngine dbEngine, IDbTransaction tran,
        List<string> mistakes, out int subject, out int grade)
    {
        subject = 0;
        grade = 0;
        var dataList = new List<MistakeEntity>();
        foreach (var id in mistakes)
        {
            var where = new WhereConditions();
            where.Add(MistakeTable.Id, id);
            var columns = new ColumnParam();
            columns.AddSelect(MistakeTable.LibId);
            columns.AddSelect(MistakeTable.Subject);
            columns.AddSelect(MistakeTable.Grade);
            var data = dbEngine.Select<MistakeEntity>(where, null, columns, null, tran).First();
            dataList.Add(data);
        }

        // 每道题都已经入库并且是同年级同学科
        if (dataList.Count <= 0
            || dataList.Count != mistakes.Count
            || 1 != dataList.Select(p => p.Subject).Distinct().Count()
            || 1 != dataList.Select(p => p.Grade).Distinct().Count())
        {
            return null;
        }
        subject = dataList[0].Subject;
        grade = dataList[0].Grade;
        if (subject < 1 || grade < 1)
        {
            return null;
        }

        return dataList.Select(p => p.LibraryId).ToList();
    }

    private static List<string> GetLibListByNeverRedoMistake(StudentDbEngine dbEngine, IDbTransaction tran,
        int subject, int grade)
    {
        var join = new JoinConditions(MistakeTable.TableName, MistakeTable.LibId,
            TaskTable.TableName, TaskTable.LibraryId, JoinType.Left);
        var where = new WhereConditions();
        where.Add(MistakeTable.Subject, subject);
        where.Add(MistakeTable.Grade, grade);
        where.AddIsNotNull(MistakeTable.LibId);
        where.AddIsNull(TaskTable.TaskId);
        var orderBy = new OrderByCondition(MistakeTable.Date);
        var columns = new ColumnParam();
        columns.AddSelect(MistakeTable.LibId);
        return dbEngine.Select(rec => rec[0].ToString(), join, where, orderBy, columns, null, tran);
    }
}