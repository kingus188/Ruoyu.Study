namespace Ruoyu.Study.Student.Infra.Database.Table;

/// <summary>
/// 词汇每日统计表
/// </summary>
public static class VocabularyDailyStatTable
{
    public const string TableName = "vocabulary_daily_stat";

    public const string Id = "id";
    public const string StudentId = "student_id";
    public const string BookId = "book_id";
    public const string Date = "date";
    public const string ReviewCount = "review_count";
    public const string CorrectCount = "correct_count";
}
