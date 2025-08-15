using Google.Protobuf;
using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Convert;
using Qz.Infra.Database.Input;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Question;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using Ruoyu.Infrastructure.Study.Tools;
using Ruoyu.QrGenerator.Contract.Protos;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using QrCodeGenerator = Ruoyu.QrGenerator.Contract.Protos.QrService.QrServiceClient;

namespace Ruoyu.Domain.Study;

public static partial class TaskService
{
    public static string New(StudentDbEngine dbEngine,
        List<KeyValuePair<string, string>> taskItemInfo, int subject, int grade)
    {
        if (taskItemInfo is not { Count: > 0 })
        {
            return string.Empty;
        }

        return dbEngine.Executor.Transaction(tran =>
        {
            var taskId = dbEngine.GenerateUtcTimeId(TaskTable.TableName, TaskTable.TaskId, null, tran);

            var list = new List<TaskItemEntity>();
            var now = DateTime.UtcNow;
            foreach (var item in taskItemInfo)
            {
                var taskEntity = new TaskItemEntity
                {
                    TaskId = taskId,
                    LibraryId = item.Key,
                    Comments = item.Value,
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

    public static Dictionary<string, List<TaskItemView>> GetUnfinished(StudentDbEngine dbEngine)
    {
        var partialWhere = new WhereConditions()
            .IsNull(TaskTable.ResultImg)
            .IsNull(TaskTable.ResultTxt);

        var where = new WhereConditions();
        where.Add(partialWhere, WhereConnector.Or)
            .IsNull(TaskTable.SubmissionDate, WhereConnector.Or)
            .IsNull(TaskTable.GradingDate, WhereConnector.Or);

        var orderBy = new OrderByCondition(TaskInfoTable.AssignedDate, true);
        var entities = dbEngine.Select(DbConverter.ToEntity<TaskItemView>, TaskItemView.JoinTable, where, orderBy);

        var result = new Dictionary<string, List<TaskItemView>>();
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

    public static List<byte[]> GetPrintImage(QrCodeGenerator qrCodeGenerator,
        StudentDbEngine stuDb, IDbTransaction stuDbTran,
        GetQuestionDb getLibDb, string taskId)
    {
        var where = new WhereConditions();
        where.Add($"{TaskTable.TableName}.{TaskTable.TaskId}", taskId);
        var orderBy = new OrderByCondition(TaskTable.ItemId);
        var taskViewItems = stuDb.Select(DbConverter.ToEntity<TaskItemView>, TaskItemView.JoinTable, where, orderBy, null, stuDbTran);
        if (taskViewItems is not { Count: > 0 })
        {
            return null;
        }

        var images = GenerateImage(qrCodeGenerator, getLibDb, taskViewItems);
        return images;
    }

    public static List<byte[]> GetPrintImage(StudentDbEngine dbEngine, string taskId)
    {
        var where = new WhereConditions();
        where.Add(TaskTable.TaskId, taskId);
        var items = dbEngine.Select<TaskItemEntity>(where, null);
        if (items == null || items.Count < 1) { return []; }

        where = new WhereConditions();
        where.In(MistakeTable.LibId, items.Select(p => p.LibraryId));
        var mistakes = dbEngine.Select<MistakeEntity>(where, null);
        if (mistakes == null || mistakes.Count < 1) { return []; }

        return mistakes.Select(p => p.Source).ToList();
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
            var where = new WhereConditions()
                .Add(TaskTable.ItemId, item.TaskItemId)
                .IsNull(TaskTable.SubmissionDate);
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

    private static List<byte[]> GenerateImage(QrCodeGenerator qrCodeGenerator,
        GetQuestionDb getLibDb,
        List<TaskItemView> tasks)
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
                    var qrCodeImg = qrCodeGenerator.GenerateQr(new GenerateQrRequest
                    {
                        Data = taskRecordId,
                        Width = 100,
                        Height = 100
                    }).Bytes.ToByteArray();
                    var idImg = ImageTool.StringToImage(taskRecordId);
                    var combineImg = ImageTool.CombineImagesToA4Proportional(qrCodeImg, idImg, question.Picture, 96);
                    result.Add(combineImg);
                }
            }
        });

        return result;
    }

    #endregion
}

public class TaskUploadCacheInfo
{
    public string Id { get; set; }

    public string TaskItemId { get; set; }
}

public delegate QuestionDbEngine GetQuestionDb(int subject, int grade);