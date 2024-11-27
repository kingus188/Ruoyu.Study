using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Student;

[MapTable(Name = RedoTaskTable.TableName)]
public class TaskEntity
{
    [MapColumn(Name = RedoTaskTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = RedoTaskTable.TaskId)]
    public string TaskId { get; set; }

    [MapColumn(Name = RedoTaskTable.LibraryId)]
    public string LibraryId { get; set; }

    [MapColumn(Name = RedoTaskTable.AssignedDate)]
    public DateTime AssignedDate { get; set; }
    
#nullable enable
    [MapColumn(Name = RedoTaskTable.ResultImg)]
    public string? ResultImg { get; set; }

    [MapColumn(Name = RedoTaskTable.ResultTxt)]
    public string? ResultTxt { get; set; }

    [MapColumn(Name = RedoTaskTable.SubmissionDate)]
    public DateTime? SubmissionDate { get; set; }

    [MapColumn(Name = RedoTaskTable.IsCorrect)]
    public string? IsCorrect { get; set; }

    [MapColumn(Name = RedoTaskTable.Feedback)]
    public string? Feedback { get; set; }

    [MapColumn(Name = RedoTaskTable.GradingDate)]
    public DateTime? GradingDate { get; set; }
}