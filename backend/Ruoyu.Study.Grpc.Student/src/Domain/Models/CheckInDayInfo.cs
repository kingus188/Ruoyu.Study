namespace Ruoyu.Study.Student.Domain.Models;

public class CheckInDayInfo
{
    public string Date { get; set; } = string.Empty;
    public bool IsCheckedIn { get; set; }
    public bool IsCompleted { get; set; }
    public int CompletedItems { get; set; }
    public int TotalItems { get; set; }
}
