using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Convert;
using Qz.Infra.Database.Params;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Question;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using Ruoyu.Infrastructure.Study.Tools;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace Ruoyu.Domain.Study;

public static class TaskService
{
    public static string AddTask(StudentDbEngine dbEngine, GetLibraryIdListForTask func)
    {
        return dbEngine.Executor.Transaction(tran =>
        {
            var libIdList = func(dbEngine, tran, out var subject, out var grade);
            if (libIdList is not { Count: > 0 })
            {
                return string.Empty;
            }

            var itemId = dbEngine.GenerateId<long>(TaskTable.TableName, TaskTable.ItemId, currentId =>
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
            foreach (var libId in libIdList)
            {
                var taskEntity = new TaskEntity
                {
                    ItemId = itemId.ToString(),
                    TaskId = taskId,
                    LibraryId = libId
                };
                itemId++;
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
        });
    }

    public static Dictionary<string, List<TaskView>> Unfinished(StudentDbEngine dbEngine)
    {
        var where = new WhereConditions();
        where.AddIsNull(TaskTable.SubmissionDate);
        var orderBy = new OrderByCondition(TaskInfoTable.AssignedDate, true);
        var entities = dbEngine.Select(DbConverter.ToEntity<TaskView>, TaskView.JoinTable, where, orderBy);
        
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

    public static List<byte[]> GetPrintImage(StudentDbEngine stuDb, IDbConnection stuDbCon,
        GetQuestionDbEventHandler getLibDb,
        string taskId, PageParam pageParam, out int totalPage, out int totalCount)
    {
        var where = new WhereConditions();
        where.Add(TaskCacheTable.TaskId, taskId);
        if (!stuDb.Exist(TaskCacheTable.TableName, where, stuDbCon))
        {
            CreateTaskCache(stuDb, stuDbCon, getLibDb, taskId);
            // 只保留最近一段时间的缓存
            DeleteTaskCache(stuDb, stuDbCon);
        }

        var caches = stuDb.PageSelect<TaskCache>(where, new OrderByCondition(TaskCacheTable.Sort), pageParam, 
            out totalPage, out totalCount, stuDbCon);
        return caches.Select(p => p.Image).ToList();
    }

    private static void CreateTaskCache(StudentDbEngine stuDb, IDbConnection stuDbCon,
        GetQuestionDbEventHandler getLibDb, string taskId)
    {
        var where = new WhereConditions();
        where.Add(TaskTable.TaskId, taskId);
        var orderBy = new OrderByCondition(TaskTable.ItemId);
        var taskViewItems = stuDb.Select(DbConverter.ToEntity<TaskView>, TaskView.JoinTable, where, orderBy, stuDbCon);
        if (taskViewItems is not { Count: > 0 })
        {
            return;
        }

        var images = GenerateImage(getLibDb, taskViewItems);

        var now = DateTime.UtcNow;
        var entities = images.Select((img, index) => new TaskCache
        {
            TaskId = taskId,
            Image = img,
            Date = now,
            Sort = index
        }).ToList();

        stuDb.Insert(entities, 5, stuDbCon);
    }

    private static List<byte[]> GenerateImage(GetQuestionDbEventHandler getLibDb,
        List<TaskView> tasks)
    {
        var dbEngine = getLibDb(tasks[0].Subject, tasks[0].Grade);
        // TODO : performance
        var result = new List<byte[]>();
        dbEngine.Executor.Execute(con =>
        {
            foreach (var task in tasks)
            {
                var question = dbEngine.Select<QuestionEntity>(task.LibraryId, con).FirstOrDefault();
                if (question != null)
                {
                    var qrCode = QrCode.Generate(task.ItemId);
                    var code = ImageTool.StringToImage(task.ItemId);
                    var combine = ImageTool.CombineImagesToA4Proportional(qrCode, code, question.Picture, 100);
                    result.Add(combine);
                }
            }
        });

        return result;
    }

    private static void DeleteTaskCache(StudentDbEngine dbEngine, IDbConnection con)
    {
        var where = new WhereConditions();
        where.Add(TaskCacheTable.Date, DateTime.UtcNow.AddDays(-60), WhereOperator.LessThan);
        dbEngine.Delete(TaskCacheTable.TableName, where, con);
    }
}

public delegate List<string> GetLibraryIdListForTask(StudentDbEngine dbEngine, IDbTransaction tran,
    out int subject, out int grade);

public delegate QuestionDbEngine GetQuestionDbEventHandler(int subject, int grade);