using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Convert;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System.Collections.Generic;
using System.Linq;

namespace Ruoyu.Domain.Study;

partial class MistakeService
{
    public static List<KeyValuePair<string, string>> GetTaskInfoByFrequency(StudentDbEngine dbEngine, 
        int subject, int grade)
    {
        // 首先应该找完全没有做过的
        var mistakes = GetNeverRedoMistake(dbEngine, subject, grade);
        //// 其次应该找做过但是错误率都还比较高的  正确次数/重做次数
        //if (mistakes.Count < count)
        //{

        //}
        //// 较长时间没有重做并且重做次数小于5次的  取最近的重做时间  
        //if (mistakes.Count < count)
        //{

        //}

        return mistakes.Select(p => new KeyValuePair<string, string>(p.LibraryId, p.Comments)).ToList();
    }

    private static List<MistakeEntity> GetNeverRedoMistake(StudentDbEngine dbEngine, 
        int subject, int grade)
    {
        var join = new JoinConditions(MistakeTable.TableName, MistakeTable.LibId,
            TaskTable.TableName, TaskTable.LibraryId, JoinType.Left);
        var where = new WhereConditions()
            .Add(MistakeTable.Subject, subject)
            .Add(MistakeTable.Grade, grade)
            .IsNotNull(MistakeTable.LibId)
            .IsNull(TaskTable.TaskId);
        var orderBy = new OrderByCondition(MistakeTable.Date);
        return dbEngine.Select(DbConverter.ToEntity<MistakeEntity>,join, where, orderBy);
    }
}