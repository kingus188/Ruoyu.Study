namespace Ruoyu.Study.Student.Infra.Database.Table;

/// <summary>
/// 打卡表
/// </summary>
public static class CheckInTable
{
    public const string TableName = "check_in";

    public const string Id = "id";
    public const string StudentId = "student_id";
    public const string Date = "date";
    public const string IsCompleted = "is_completed";
    public const string CreatedAt = "created_at";
}

/// <summary>
/// 打卡项目表
/// </summary>
public static class CheckInItemTable
{
    public const string TableName = "check_in_item";

    public const string Id = "id";
    public const string CheckInId = "check_in_id";
    public const string Type = "type";
    public const string WordId = "word_id";
    public const string IsCompleted = "is_completed";
    public const string CompletedAt = "completed_at";
}
