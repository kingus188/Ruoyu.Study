using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;
using System.Collections.Generic;
using System.Data;

namespace Ruoyu.Domain.Study;

public static class StudyTaskService
{
    internal static string AddTask(List<string> libraryIdList,
        StudentDbEngine dbEngine, IDbTransaction tran)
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
        foreach (var libraryId in libraryIdList)
        {
            var redoEntity = new TaskEntity
            {
                Id = redoId.ToString(),
                TaskId = taskId,
                LibraryId = libraryId,
                AssignedDate = now
            };
            redoId++;
            list.Add(redoEntity);
        }
        dbEngine.Insert(list, 10, null, tran);

        return taskId;
    }
}