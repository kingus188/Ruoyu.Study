using System;

namespace Ruoyu.Study.Homework.Domain.Models;

public class HomeworkDailySubmissionModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid HomeworkId { get; set; }
    public Guid StudentId { get; set; }
    public DateOnly SubDate { get; set; }
    public List<string> ImagePaths { get; set; } = new();
    public string Status { get; set; } = "submitted";
    public float? Score { get; set; }
    public float Penalty { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class CalendarViewModel
{
    public int RequiredDays { get; set; }
    public DateOnly WindowStart { get; set; }
    public DateOnly WindowEnd { get; set; }
    public List<CalendarDayEntry> Submissions { get; set; } = new();
}

public class CalendarDayEntry
{
    public DateOnly Date { get; set; }
    public string Status { get; set; } = "absent"; // absent / submitted / late / reviewed
    public int ImageCount { get; set; }
    public float? Score { get; set; }
    public float Penalty { get; set; }
}

public class StudentProgressModel
{
    public string StudentId { get; set; } = string.Empty;
    public int ActualDays { get; set; }
    public double CompletionRate { get; set; }
    public double FinalScore { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateOnly? LastSubmittedOn { get; set; }
}

public class DailyScoreInput
{
    public DateOnly Date { get; set; }
    public double Score { get; set; }
    public string? Comment { get; set; }
}

public class ScoringResult
{
    public double FinalScore { get; set; }
    public double CompletionRate { get; set; }
    public double AvgDailyScore { get; set; }
    public double TotalPenalty { get; set; }
    public double Bonus { get; set; }
}

public static class HomeworkTypeConstants
{
    public const string Normal = "Normal";
    public const string PeriodicCheckIn = "PeriodicCheckIn";
    public const string PrintThenSubmit = "PrintThenSubmit"; // reserved
}

public static class PeriodModeConstants
{
    public const string ConsecutiveDays = "consecutive_days";
    public const string WindowGrace = "window_grace";
}

public static class ScoringModelConstants
{
    public const string CompletionRate = "completion_rate";
    public const string DailyAvg = "daily_avg";   // reserved
    public const string Manual = "manual";         // reserved
}

public static class SubmissionStatusConstants
{
    public const string Submitted = "submitted";
    public const string Late = "late";
    public const string Reviewed = "reviewed";
    public const string Absent = "absent";
}
