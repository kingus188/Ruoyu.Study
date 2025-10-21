using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Ruoyu.Infrastructure.Study.Database;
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
            var where = new WhereConditions()
                .Add(TaskTable.TaskId, taskId)
                .Add(new WhereConditions()
                    .IsNotNull(TaskTable.ResultImg, WhereConnector.Or)
                    .IsNotNull(TaskTable.ResultTxt, WhereConnector.Or)
                    );
            if (dbEngine.Exist(TaskTable.TableName, where, null, tran))
            {
                return false;
            }

            where = new WhereConditions()
                .Add(TaskInfoTable.TaskId, taskId);
            dbEngine.Delete(TaskInfoTable.TableName, where, null, tran);

            where = new WhereConditions()
                .Add(TaskPrintCacheTable.TaskId, taskId);
            dbEngine.Delete(TaskPrintCacheTable.TableName, where, null, tran);

            where = new WhereConditions()
                .Add(TaskTable.TaskId, taskId);
            dbEngine.Delete(TaskTable.TableName, where, null, tran);

            return true;
        });
    }

    public static (bool, string) Grading(StudentDbEngine dbEngine, string taskId, long itemId, 
        bool isCorrect, string comments, byte[] gradingImage = null)
    {
        return dbEngine.Executor.Execute(con =>
        {
            var taskItem = GetTaskItem(out var where, dbEngine, taskId, itemId, con);
            if (taskItem == null)
            {
                return (false, "Can not find task item");
            }

            if (taskItem.IsCorrect.HasValue
                && taskItem.IsCorrect.Value == isCorrect 
                && string.IsNullOrEmpty(comments)
                && gradingImage == null)
            {
                // 无任何修改不需要更新数据库
                return (true, string.Empty);
            }

            var input = new InputValues();
            input.Add(TaskTable.IsCorrect, isCorrect);
            input.Add(TaskTable.Feedback, comments);
            input.Add(TaskTable.GradingDate, DateTime.UtcNow);
            if (gradingImage != null)
            {
                input.Add(TaskTable.GradingImg, gradingImage);
            }
            
            var updated = dbEngine.Update(TaskTable.TableName, input, where, con);
            if(updated != 1)
            {
                throw new InvalidOperationException();
            }

            return (true, string.Empty);
        });
    }
}