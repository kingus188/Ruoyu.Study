using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Convert;
using Qz.Infra.Database.Params;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace Ruoyu.Domain.Study;

public static class StudyTaskService
{
    public static Dictionary<string, List<TaskView>> Unfinished(StudentDbEngine dbEngine)
    {
        var join = new JoinConditions(TaskTable.TableName, TaskTable.TaskId, 
            TaskInfoTable.TableName, TaskInfoTable.TaskId, JoinType.Left);
        var where = new WhereConditions();
        where.AddIsNull(TaskTable.SubmissionDate);
        var orderBy = new OrderByCondition(TaskInfoTable.AssignedDate, true);
        var entities = dbEngine.Select(DbConverter.ToEntity<TaskView>, join, where, orderBy);
        
        var result = new Dictionary<string, List<TaskView>>();
        foreach (var item in entities)
        {
            if(!result.ContainsKey(item.TaskId))
            {
                result.Add(item.TaskId, new List<TaskView>());
            }

            result[item.TaskId].Add(item);
        }
        return result;
    }

    public static List<string> GetPrintDetail(StudentDbEngine dbEngine, 
        Func<int, int, QuestionDbEngine> getLibDb, 
        string taskId, PageParam pageParam, out int totalPage, out int totalCount)
    {
        var where = new WhereConditions();
        where.Add(TaskTable.TaskId, taskId);
        var orderBy = new OrderByCondition(TaskTable.Id);
        var libIds = dbEngine.PageSelect(rec => rec[0].ToString(),
            TaskTable.TableName, where, orderBy, pageParam, out totalPage, out totalCount);

        var taskInfo = dbEngine.Select<TaskInfoEntity>(taskId).First();

        var libDbEngine = getLibDb(taskInfo.Subject, taskInfo.Grade);
        return QuestionService.GetPicBase64(libDbEngine, libIds);
    }

    internal static string AddTask(StudentDbEngine dbEngine, IDbTransaction tran,
        List<string> libraryIdList, int subject, int grade)
    {
        var redoId = dbEngine.GenerateId<long>(TaskTable.TableName, TaskTable.Id, currentId =>
        {
            if (currentId <= 0)
            {
                return long.Parse(DateTime.UtcNow.ToString("yyMMddHHmm")) * 100;
            }
            return currentId + 100;
        }, null, tran);

        var taskId = dbEngine.GenerateUtcTimeId(TaskTable.TableName, TaskTable.TaskId, null, tran);

        var list = new List<TaskEntity>();
        var now = DateTime.UtcNow;
        foreach (var libId in libraryIdList)
        {
            var redoEntity = new TaskEntity
            {
                Id = redoId.ToString(),
                TaskId = taskId,
                LibraryId = libId
            };
            redoId++;
            list.Add(redoEntity);
        }

        var taskInfo = new TaskInfoEntity
        {
            TaskId = taskId,
            Subject = subject,
            Grade = grade,
            AssignedDate = now
        };

        dbEngine.Insert(list, 10, null, tran);
        dbEngine.Insert(taskInfo, null, tran);

        return taskId;
    }
}