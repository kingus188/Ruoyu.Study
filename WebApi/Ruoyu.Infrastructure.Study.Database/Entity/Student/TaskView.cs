using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Student;

public class TaskView
{
    [MapColumn(Name = TaskTable.ItemId)]
    public string ItemId { get; set; }

    [MapColumn(Name = TaskTable.TaskId)]
    public string TaskId { get; set; }

    [MapColumn(Name = TaskTable.LibraryId)]
    public string LibraryId { get; set; }

    [MapColumn(Name = TaskInfoTable.Subject)]
    public int Subject { get; set; }

    [MapColumn(Name = TaskInfoTable.Grade)]
    public int Grade { get; set; }

    [MapColumn(Name = TaskInfoTable.AssignedDate)]
    public DateTime AssignedDate { get; set; }
}