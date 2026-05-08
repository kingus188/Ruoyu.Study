using System;

namespace Ruoyu.Study.Student.Domain.Models;

public class CheckInModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string StudentId { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class CheckInItemModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CheckInId { get; set; }
    public int Type { get; set; }
    public bool IsCompleted { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
