using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Student;

[MapTable(Name = TaskCacheTable.TableName)]
public class TaskCache
{
    [MapColumn(Name = TaskCacheTable.TaskId)]
    public string TaskId { get; set; }

    [MapColumn(Name = TaskCacheTable.TaskId)]
    public DateTime Date { get; set; }

    [MapColumn(Name = TaskCacheTable.TaskId)]
    public byte[] Image { get; set; }

    [MapColumn(Name = TaskCacheTable.TaskId)]
    public int Sort { get; set; }
}