using System;
using System.Collections.Generic;

namespace Ruoyu.Study.Homework.Domain.Models;

public class HomeworkModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string StudentId { get; set; } = string.Empty;
    public int Subject { get; set; }
    public int Grade { get; set; }
    public string? Title { get; set; }
    public int Status { get; set; }
    public DateTimeOffset? Deadline { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }

    // PeriodicCheckIn fields
    public string HomeworkType { get; set; } = "Normal";
    public string? PeriodMode { get; set; }
    public int? PeriodDays { get; set; }
    public int? WindowDays { get; set; }
    public DateOnly? StartDate { get; set; }
    public string ScoringModel { get; set; } = "completion_rate";
    public Guid? TeacherId { get; set; }
}

public class HomeworkDetailModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid HomeworkId { get; set; }
    public List<string> ImagePaths { get; set; } = new();
    public string? Comments { get; set; }
}

public class HomeworkProcessLogModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid HomeworkId { get; set; }
    public int Action { get; set; }
    public string? Details { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
