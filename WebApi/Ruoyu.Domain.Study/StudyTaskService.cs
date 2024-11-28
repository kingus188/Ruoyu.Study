using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Params;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;
using System.Collections.Generic;
using System.Data;

namespace Ruoyu.Domain.Study;

public static class StudyTaskService
{
    public static Dictionary<string, List<TaskEntity>> Unfinished(StudentDbEngine dbEngine)
    {
        var where = new WhereConditions();
        where.AddIsNull(TaskTable.SubmissionDate);
        var entities = dbEngine.Select<TaskEntity>(where, null);
        
        var result = new Dictionary<string, List<TaskEntity>>();
        foreach (var item in entities)
        {
            if(!result.ContainsKey(item.TaskId))
            {
                result.Add(item.TaskId, new List<TaskEntity>());
            }

            result[item.TaskId].Add(item);
        }
        return result;
    }

    public static List<string> GetPrintDetail(StudentDbEngine stuDbEngine, QuestionDbEngine libDbEngine, 
        string taskId, PageParam pageParam, out int totalCount, out int totalPage)
    {
        totalCount = 0;
        totalPage = 0;
        return new List<string>();
    }

    internal static string AddTask(StudentDbEngine dbEngine, IDbTransaction tran,
        List<string> libraryIdList)
    {
        var taskId = dbEngine.GenerateUtcTimeId(TaskTable.TableName, TaskTable.TaskId, null, tran);

        var redoId = dbEngine.GenerateId<long>(TaskTable.TableName, TaskTable.Id, currentId =>
        {
            if (currentId <= 0)
            {
                return long.Parse(DateTime.UtcNow.ToString("yyMMddHHmm")) * 100;
            }
            return currentId + 100;
        }, null, tran);

        var list = new List<TaskEntity>();
        var now = DateTime.UtcNow;
        foreach (var libId in libraryIdList)
        {
            var redoEntity = new TaskEntity
            {
                Id = redoId.ToString(),
                TaskId = taskId,
                LibraryId = libId,
                AssignedDate = now
            };
            redoId++;
            list.Add(redoEntity);
        }
        dbEngine.Insert(list, 10, null, tran);

        return taskId;
    }
}