using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Student;

[MapTable(Name = TaskPrintCacheTable.TableName)]
public class TaskPrintCacheEntity
{
    [MapColumn(Name = TaskPrintCacheTable.TaskId)]
    public string TaskId { get; set; }

    [MapColumn(Name = TaskPrintCacheTable.Date)]
    public DateTime Date { get; set; }

    [MapColumn(Name = TaskPrintCacheTable.Image)]
    public byte[] Image { get; set; }

    [MapColumn(Name = TaskPrintCacheTable.Sort)]
    public int Sort { get; set; }
}