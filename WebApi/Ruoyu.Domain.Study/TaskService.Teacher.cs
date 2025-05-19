using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;

namespace Ruoyu.Domain.Study;

partial class TaskService
{
    public static bool Delete(StudentDbEngine dbEngine,
        string taskId)
    {
        return dbEngine.Executor.Transaction(tran =>
        {
            // 如果此任务下面存在有已提交的条目，不允许删除
            var where = new WhereConditions();
            where.Add(TaskTable.TaskId, taskId);
            var partialWhere = new WhereConditions();
            partialWhere.AddIsNotNull(TaskTable.ResultImg, WhereConnector.Or);
            partialWhere.AddIsNotNull(TaskTable.ResultTxt, WhereConnector.Or);
            where.Add(partialWhere);
            if (dbEngine.Exist(TaskTable.TableName, where, null, tran))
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

    public static (bool, string) Grading(StudentDbEngine dbEngine, string taskId, long itemId, 
        bool isCorrect, string comments)
    {
        return dbEngine.Executor.Transaction(tran =>
        {
            var taskItem = GetTaskItem(out var where, dbEngine, taskId, itemId, null, tran);
            if (taskItem == null)
            {
                return (false, "Can not find task item");
            }

            if (taskItem.IsCorrect.HasValue
                && taskItem.IsCorrect.Value == isCorrect 
                && string.IsNullOrEmpty(comments))
            {
                return (true, string.Empty);
            }

            var input = new InputValues();
            input.Add(TaskTable.IsCorrect, isCorrect);
            input.Add(TaskTable.Feedback, comments);
            input.Add(TaskTable.GradingDate, DateTime.UtcNow);
            var updated = dbEngine.Update(TaskTable.TableName, input, where, null, tran);

            if(isCorrect)
            {
                // 已经做对，就不需要执行后面的逻辑
                return (updated == 1, string.Empty);
            }

            // 执行到这里，首先说明这次没有作对
            if (taskItem.IsCorrect is false)
            { 
                // 如果之前已经批改这道题为做错了，这次就不需要添加重做任务了
                return (updated == 1, string.Empty); 
            }

            // 如果做错了，或者将之前的记录从正确修改为错误，就自动重新再做
            var taskEntity = new TaskEntity
            {
                TaskId = taskItem.TaskId,
                LibraryId = taskItem.LibraryId
            };
            var added = dbEngine.Insert(taskEntity, null, tran);
            return (updated == 1 && added == 1, string.Empty);
        });
    }
}