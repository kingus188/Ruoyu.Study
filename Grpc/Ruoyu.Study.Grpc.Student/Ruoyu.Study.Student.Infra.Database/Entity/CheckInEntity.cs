using Qz.Infra.Database.Entity;
using Ruoyu.Study.Student.Infra.Database.Table;

namespace Ruoyu.Study.Student.Infra.Database.Entity;

/// <summary>
/// 打卡实体
/// </summary>
[MapTable(Name = CheckInTable.TableName)]
public class CheckInEntity
{
    [MapColumn(Name = CheckInTable.Id, PrimaryKey = true)]
    public string Id { get; set; } = string.Empty;

    [MapColumn(Name = CheckInTable.StudentId)]
    public string StudentId { get; set; } = string.Empty;

    [MapColumn(Name = CheckInTable.Date)]
    public string Date { get; set; } = string.Empty;  // yyyy-MM-dd

    [MapColumn(Name = CheckInTable.IsCompleted)]
    public bool IsCompleted { get; set; }

    [MapColumn(Name = CheckInTable.CreatedAt)]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// 打卡项目实体
/// </summary>
[MapTable(Name = CheckInItemTable.TableName)]
public class CheckInItemEntity
{
    [MapColumn(Name = CheckInItemTable.Id, PrimaryKey = true)]
    public string Id { get; set; } = string.Empty;

    [MapColumn(Name = CheckInItemTable.CheckInId)]
    public string CheckInId { get; set; } = string.Empty;

    [MapColumn(Name = CheckInItemTable.Type)]
    public int Type { get; set; }  // 0=拼写, 1=意思, 2=背诵

    [MapColumn(Name = CheckInItemTable.WordId)]
    public string? WordId { get; set; }

    [MapColumn(Name = CheckInItemTable.IsCompleted)]
    public bool IsCompleted { get; set; }

    [MapColumn(Name = CheckInItemTable.CompletedAt)]
    public DateTime? CompletedAt { get; set; }
}
