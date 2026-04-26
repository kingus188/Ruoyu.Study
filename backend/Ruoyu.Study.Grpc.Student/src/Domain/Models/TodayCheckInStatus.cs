using System;

namespace Ruoyu.Study.Student.Domain.Models;

public class TodayCheckInStatus
{
    public bool HasCheckIn { get; set; }
    public Guid CheckInId { get; set; }
    public bool IsCompleted { get; set; }
    public int CompletedItems { get; set; }
    public int TotalItems { get; set; }
}
