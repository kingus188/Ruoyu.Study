using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Convert;
using Qz.Infra.Database.Input;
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
    public static string AddNew(StudentDbEngine dbEngine,
        GetLibraryIdListForTask func)
    {
        return dbEngine.Executor.Transaction(tran =>
        {
            var libIdList = func(dbEngine, tran, out var subject, out var grade);
            if (libIdList is not { Count: > 0 })
            {
                return string.Empty;
            }

            var taskId = dbEngine.GenerateUtcTimeId(TaskTable.TableName, TaskTable.TaskId, null, tran);

            var list = new List<TaskEntity>();
            var now = DateTime.UtcNow;
            foreach (var libId in libIdList)
            {
                var taskEntity = new TaskEntity
                {
                    TaskId = taskId,
                    LibraryId = libId
                };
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
            if (!result.ContainsKey(item.TaskId))
            {
                result.Add(item.TaskId, new List<TaskView>());
            }

            result[item.TaskId].Add(item);
        }
        return result;
    }

    public static List<byte[]> GetPrintImage(StudentDbEngine stuDb, IDbTransaction stuDbTran,
        GetQuestionDb getLibDb,
        string taskId, PageParam pageParam, out int totalPage, out int totalCount)
    {
        var where = new WhereConditions();
        where.Add(TaskPrintCacheTable.TaskId, taskId);
        if (!stuDb.Exist(TaskPrintCacheTable.TableName, where, null, stuDbTran))
        {
            CreateTaskPrintCache(stuDb, stuDbTran, getLibDb, taskId);
            // 只保留最近一段时间的缓存
            DeleteTaskPrintCache(stuDb, stuDbTran);
        }

        var caches = stuDb.PageSelect<TaskPrintCacheEntity>(where, 
            new OrderByCondition(TaskPrintCacheTable.Sort), pageParam,
            out totalPage, out totalCount, null, stuDbTran);
        return caches.Select(p => p.Image).ToList();
    }

    public static List<TaskUploadCacheEntity> CheckUploadCache(StudentDbEngine dbEngine, IDbTransaction tran,
        List<TaskUploadCacheInfo> data)
    {
        if (data.Any(p =>
            string.IsNullOrEmpty(p.Id)
            || string.IsNullOrEmpty(p.TaskItemId)))
        {
            return null;
        }

        foreach(var item in data)
        {
            var where = new WhereConditions();
            where.Add(TaskTable.ItemId, item.TaskItemId);
            where.AddIsNull(TaskTable.SubmissionDate);
            if(!dbEngine.Exist(TaskTable.TableName, where, null, tran))
            {
                return null;
            }
        }

        var result = new List<TaskUploadCacheEntity>();
        foreach(var item in data)
        {
            var entity = dbEngine.Select<TaskUploadCacheEntity>(item.Id, null, tran).FirstOrDefault();
            if (entity == null)
            {
                return null;
            }
            result.Add(entity);
        }

        return result;
    }

    public static void CommitUploadCache(StudentDbEngine dbEngine, IDbTransaction tran,
        List<TaskUploadCacheEntity> entities)
    {
        var now = DateTime.UtcNow;
        foreach (var item in entities)
        {
            var input = new InputValues();
            input.Add(TaskTable.SubmissionDate, now);
            input.Add(TaskTable.ResultImg, item.UploadImage);
            var where = new WhereConditions();
            where.Add(TaskTable.ItemId, item.TaskItemId);
            dbEngine.Update(TaskTable.TableName, input, where, null, tran);

            dbEngine.Delete<TaskUploadCacheEntity>(item.Id, null, tran);
        }
    }

    private static void CreateTaskPrintCache(StudentDbEngine dbEngin, IDbTransaction tran,
        GetQuestionDb getLibDb, string taskId)
    {
        var where = new WhereConditions();
        where.Add($"{TaskTable.TableName}.{TaskTable.TaskId}", taskId);
        var orderBy = new OrderByCondition(TaskTable.ItemId);
        var taskViewItems = dbEngin.Select(DbConverter.ToEntity<TaskView>, TaskView.JoinTable, where, orderBy, null, tran);
        if (taskViewItems is not { Count: > 0 })
        {
            return;
        }

        var images = GenerateImage(getLibDb, taskViewItems);

        var now = DateTime.UtcNow;
        var entities = images.Select((img, index) => new TaskPrintCacheEntity
        {
            TaskId = taskId,
            Image = img,
            Date = now,
            Sort = index
        }).ToList();

        dbEngin.Insert(entities, 5, null, tran);
    }

    private static List<byte[]> GenerateImage(GetQuestionDb getLibDb,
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
                    var taskRecordId = task.ItemId.ToString().PadLeft(5, '0');
                    var qrCode = QrCode.Generate(taskRecordId);
                    var code = ImageTool.StringToImage(taskRecordId);
                    var combine = ImageTool.CombineImagesToA4Proportional(qrCode, code, question.Picture, 100);
                    result.Add(combine);
                }
            }
        });

        return result;
    }

    private static List<byte[]> GetQuestionImages(GetQuestionDb getLibDb,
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
                    result.Add(question.Picture);
                }
            }
        });

        return result;
    }

    private static void DeleteTaskPrintCache(StudentDbEngine dbEngine, IDbTransaction tran)
    {
        var where = new WhereConditions();
        where.Add(TaskPrintCacheTable.Date, DateTime.UtcNow.AddDays(-60), WhereOperator.LessThan);
        dbEngine.Delete(TaskPrintCacheTable.TableName, where, null, tran);
    }
}

public class TaskUploadCacheInfo
{
    public string Id { get; set; }

    public string TaskItemId { get; set; }
}

public delegate List<string> GetLibraryIdListForTask(StudentDbEngine dbEngine, IDbTransaction tran,
    out int subject, out int grade);

public delegate QuestionDbEngine GetQuestionDb(int subject, int grade);