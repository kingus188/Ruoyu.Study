using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;
using System.Data;
using System.IO;

namespace Ruoyu.Domain.Study;

partial class TaskService
{
    public static bool Commit(StudentDbEngine dbEngine, string taskId, long itemId, 
        byte[] image, string content)
    {
        return dbEngine.Executor.Execute(con =>
        {
            var taskItem = GetTaskItem(out var where, dbEngine, taskId, itemId, con);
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

            // 如果提交的是之前已经提交过，并且是被批改为错误的题，尝试找到自动生成的另外一条重做数据
            if (taskItem.IsCorrect.HasValue)
            {
                where = new WhereConditions();
                where.Add(TaskTable.TaskId, taskId);
                where.Add(TaskTable.LibraryId, taskItem.LibraryId);
                where.AddIsNull(TaskTable.SubmissionDate);
                var newTaskItem = dbEngine.First<TaskEntity>(where, null, con);
                if (newTaskItem != null && newTaskItem.ItemId != taskItem.ItemId)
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

    private static TaskEntity GetTaskItem(out WhereConditions where, StudentDbEngine dbEngine, 
        string taskId, long itemId, IDbConnection con = null, IDbTransaction tran = null)
    {
        where = new WhereConditions();
        where.Add(TaskTable.TaskId, taskId);
        where.Add(TaskTable.ItemId, itemId);
        var taskItem = dbEngine.First<TaskEntity>(where, null, con, tran);
        return taskItem;
    }
}