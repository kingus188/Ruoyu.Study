using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Student;

public class TaskItemView
{
    public static JoinConditions JoinTable = new JoinConditions(TaskTable.TableName, TaskTable.TaskId,
        TaskInfoTable.TableName, TaskInfoTable.TaskId, JoinType.Left);

    [MapColumn(Name = TaskInfoTable.Subject)]
    public int Subject { get; set; }

    [MapColumn(Name = TaskInfoTable.Grade)]
    public int Grade { get; set; }

    [MapColumn(Name = TaskInfoTable.AssignedDate)]
    public DateTime AssignedDate { get; set; }

    [MapColumn(Name = TaskTable.ItemId)]
    public long ItemId { get; set; }

    [MapColumn(Name = TaskTable.TaskId)]
    public string TaskId { get; set; }

    [MapColumn(Name = TaskTable.LibraryId)]
    public string LibraryId { get; set; }

    [MapColumn(Name = TaskTable.SubmissionDate)]
    public DateTime? SubmissionDate { get; set; }

    [MapColumn(Name = TaskTable.IsCorrect)]
    public bool? IsCorrect { get; set; }

    [MapColumn(Name = TaskTable.GradingDate)]
    public DateTime? GradingDate { get; set; }
}