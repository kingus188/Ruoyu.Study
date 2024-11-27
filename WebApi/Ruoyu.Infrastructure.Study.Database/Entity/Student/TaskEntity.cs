using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Student;

[MapTable(Name = TaskTable.TableName)]
public class TaskEntity
{
    [MapColumn(Name = TaskTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = TaskTable.TaskId)]
    public string TaskId { get; set; }

    [MapColumn(Name = TaskTable.LibraryId)]
    public string LibraryId { get; set; }

    [MapColumn(Name = TaskTable.AssignedDate)]
    public DateTime AssignedDate { get; set; }
    
#nullable enable
    [MapColumn(Name = TaskTable.ResultImg)]
    public string? ResultImg { get; set; }

    [MapColumn(Name = TaskTable.ResultTxt)]
    public string? ResultTxt { get; set; }

    [MapColumn(Name = TaskTable.SubmissionDate)]
    public DateTime? SubmissionDate { get; set; }

    [MapColumn(Name = TaskTable.IsCorrect)]
    public string? IsCorrect { get; set; }

    [MapColumn(Name = TaskTable.Feedback)]
    public string? Feedback { get; set; }

    [MapColumn(Name = TaskTable.GradingDate)]
    public DateTime? GradingDate { get; set; }
}