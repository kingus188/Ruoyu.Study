using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Student;

[MapTable(Name = TaskInfoTable.TableName)]
public class TaskInfoEntity
{
    [MapColumn(Name = TaskInfoTable.TaskId, PrimaryKey = true)]
    public string TaskId { get; set; }

    [MapColumn(Name = TaskInfoTable.Subject)]
    public int Subject { get; set; }

    [MapColumn(Name = TaskInfoTable.Grade)]
    public int Grade { get; set; }

    [MapColumn(Name = TaskInfoTable.AssignedDate)]
    public DateTime AssignedDate { get; set; }
}