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

    public static List<byte[]> GetPrintDetail(StudentDbEngine dbEngine,
        Func<int, int, QuestionDbEngine> getLibDb,
        string taskId, PageParam pageParam, out int totalPage, out int totalCount)
    {
        var where = new WhereConditions();
        where.Add(TaskTable.TaskId, taskId);
        var orderBy = new OrderByCondition(TaskTable.ItemId);
        var columns = new ColumnParam();
        columns.AddSelect(TaskTable.ItemId);
        columns.AddSelect(TaskTable.LibraryId);
        var taskItems = dbEngine.PageSelect(rec => new TaskEntity
            {
                ItemId = rec[0].ToString(),
                LibraryId = rec[1].ToString()
            },
            TaskTable.TableName, where, orderBy, columns, pageParam, out totalPage, out totalCount);

        var taskInfo = dbEngine.Select<TaskInfoEntity>(taskId).First();

        var libDbEngine = getLibDb(taskInfo.Subject, taskInfo.Grade);
        return QuestionService.GetPictures(libDbEngine, taskItems);
    }

    public static string AddTask(StudentDbEngine dbEngine, GetLibraryIdDelegate func)
    {
        return dbEngine.Executor.Transaction(tran =>
        {
            var libIdList = func(dbEngine, tran, out var subject, out var grade);
            if (libIdList is not { Count: > 0 })
            {
                return string.Empty;
            }
            return AddTask(dbEngine, tran, libIdList, subject, grade);
        });
    }

    private static string AddTask(StudentDbEngine dbEngine, IDbTransaction tran,
        List<string> libraryIdList, int subject, int grade)
    {
        var recordId = dbEngine.GenerateId<long>(TaskTable.TableName, TaskTable.ItemId, currentId =>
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
            var taskEntity = new TaskEntity
            {
                ItemId = recordId.ToString(),
                TaskId = taskId,
                LibraryId = libId
            };
            recordId++;
            list.Add(taskEntity);
        }

        var taskInfo = new TaskInfoEntity
        {
            TaskId = taskId,
            Subject = subject,
            Grade = grade,
            AssignedDate = now
        };

        dbEngine.Insert(list, 50, null, tran);
        dbEngine.Insert(taskInfo, null, tran);

        return taskId;
    }
}

public delegate List<string> GetLibraryIdDelegate(StudentDbEngine dbEngine, IDbTransaction tran,
    out int subject, out int grade);