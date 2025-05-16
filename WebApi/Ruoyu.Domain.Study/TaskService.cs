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
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Ruoyu.Domain.Study;

public static partial class TaskService
{
    public static string New(StudentDbEngine dbEngine,
        List<string> libraryIds, int subject, int grade)
    {
        if (libraryIds is not { Count: > 0 })
        {
            return string.Empty;
        }

        return dbEngine.Executor.Transaction(tran =>
        {
            var taskId = dbEngine.GenerateUtcTimeId(TaskTable.TableName, TaskTable.TaskId, null, tran);

            var list = new List<TaskEntity>();
            var now = DateTime.UtcNow;
            foreach (var libId in libraryIds)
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

    public static bool Delete(StudentDbEngine dbEngine, 
        string taskId)
    {
        return dbEngine.Executor.Transaction(tran =>
        {
            var where = new WhereConditions();
            where.Add(TaskTable.TaskId, taskId);
            where.AddIsNotNull(TaskTable.ResultImg);
            where.AddIsNotNull(TaskTable.ResultTxt);
            if(dbEngine.Exist(TaskTable.TableName, where, null, tran))
            {
                return false;
            }

            where = new WhereConditions();
            where.Add(TaskInfoTable.TaskId, taskId);
            dbEngine.Delete(TaskInfoTable.TableName, where, null, tran);

            where = new WhereConditions();
            where.Add(TaskPrintCacheTable.TaskId, taskId);
            dbEngine.Delete(TaskPrintCacheTable.TableName, where, null, tran);

            where = new WhereConditions();
            where.Add(TaskTable.TaskId, taskId);
            dbEngine.Delete(TaskTable.TableName, where, null, tran);

            return true;
        });
    }

    public static Dictionary<string, List<TaskView>> GetUnfinished(StudentDbEngine dbEngine)
    {
        var partialWhere = new WhereConditions();
        partialWhere.AddIsNull(TaskTable.ResultImg);
        partialWhere.AddIsNull(TaskTable.ResultTxt);

        var where = new WhereConditions();
        where.Add(partialWhere, WhereConnector.Or);
        where.AddIsNull(TaskTable.SubmissionDate, WhereConnector.Or);
        where.AddIsNull(TaskTable.GradingDate, WhereConnector.Or);

        var orderBy = new OrderByCondition(TaskInfoTable.AssignedDate, true);
        var entities = dbEngine.Select(DbConverter.ToEntity<TaskView>, TaskView.JoinTable, where, orderBy);

        var result = new Dictionary<string, List<TaskView>>();
        foreach (var item in entities)
        {
            if (!result.ContainsKey(item.TaskId))
            {
                result.Add(item.TaskId, []);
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

        // always delete cache, need remove
        stuDb.Delete(TaskPrintCacheTable.TableName, where, null, stuDbTran);// TODO: remove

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

    public static List<byte[]> GetPrintImage(StudentDbEngine dbEngine, string taskId)
    {
        var where = new WhereConditions();
        where.Add(TaskTable.TaskId, taskId);
        var items = dbEngine.Select<TaskEntity>(where, null);
        if (items == null || items.Count < 1) { return []; }

        where = new WhereConditions();
        foreach(var item in items)
        {
            where.Add(MistakeTable.LibId, item.LibraryId, WhereOperator.Equal, WhereConnector.Or);
        }
        var mistakes = dbEngine.Select<MistakeEntity>(where, null);
        if (mistakes == null || mistakes.Count < 1) { return []; }

        return mistakes.Select(p => p.Source).ToList();
    }

    public static bool Commit(StudentDbEngine dbEngine,
        string taskId, long itemId, byte[] image, string content)
    {
        return dbEngine.Executor.Execute(con =>
        {
            var where = new WhereConditions();
            where.Add(TaskTable.ItemId, itemId);
            where.Add(TaskTable.TaskId, taskId);
            var taskItem = dbEngine.First<TaskEntity>(where, null, con);

            if (taskItem == null)
            {
                throw new FileNotFoundException("No any task item.");
            }
            if (taskItem.IsCorrect.HasValue 
                && taskItem.IsCorrect.Value 
                && taskItem.GradingDate.HasValue
                && taskItem.GradingDate > DateTime.MinValue)
            {
                throw new InvalidOperationException("Task item closed.");
            }

            if(taskItem.IsCorrect.HasValue)
            {
                // 如果提交的是之前已经提交过，并且是被批改为错误的题，尝试找到自动生成的另外一条重做数据
                where = new WhereConditions();
                where.Add(TaskTable.TaskId, taskId);
                where.Add(TaskTable.LibraryId, taskItem.LibraryId);
                where.AddIsNull(TaskTable.SubmissionDate);
                var newTaskItem = dbEngine.First<TaskEntity>(where, null, con);
                if(newTaskItem != null && newTaskItem.ItemId != taskItem.ItemId)
                {
                    taskItem = newTaskItem;
                    where = new WhereConditions();
                    where.Add(TaskTable.ItemId, taskItem.ItemId);
                    where.Add(TaskTable.TaskId, taskId);
                }
            }

            var input = new InputValues();
            input.Add(TaskTable.ResultImg, image);
            input.Add(TaskTable.ResultTxt, content);
            input.Add(TaskTable.SubmissionDate, DateTime.UtcNow);

            var ret = dbEngine.Update(TaskTable.TableName, input, where, con);
            return ret == 1;
        });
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
            var entity = dbEngine.SelectById<TaskUploadCacheEntity>(item.Id, null, tran);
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

    #region Private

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
                var question = dbEngine.SelectById<QuestionEntity>(task.LibraryId, con);
                if (question != null)
                {
                    var taskRecordId = task.ItemId.ToString().PadLeft(5, '0');
                    var qrCode = QrCode.Generate(taskRecordId);
                    var code = ImageTool.StringToImage(taskRecordId);
                    var combine = ImageTool.CombineImagesToA4Proportional(qrCode, code, question.Picture, 96);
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
                var question = dbEngine.SelectById<QuestionEntity>(task.LibraryId, con);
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

    #endregion
}

public class TaskUploadCacheInfo
{
    public string Id { get; set; }

    public string TaskItemId { get; set; }
}

public delegate QuestionDbEngine GetQuestionDb(int subject, int grade);