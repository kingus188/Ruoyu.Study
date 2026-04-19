using System;

namespace Ruoyu.Study.Student.Domain.Models;

public class CheckInModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string StudentId { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class CheckInItemModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CheckInId { get; set; }
    public int Type { get; set; }
    public string? WordId { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAt { get; set; }
}
