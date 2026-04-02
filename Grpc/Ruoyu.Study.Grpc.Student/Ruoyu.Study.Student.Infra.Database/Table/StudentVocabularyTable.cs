namespace Ruoyu.Study.Student.Infra.Database.Table;

/// <summary>
/// 学生词汇表
/// </summary>
public static class StudentVocabularyTable
{
    public const string TableName = "student_vocabulary";

    public const string Id = "id";
    public const string StudentId = "student_id";
    public const string BookId = "book_id";
    public const string WordId = "word_id";
    public const string AddedAt = "added_at";
    public const string NextReview = "next_review";
    public const string ReviewCount = "review_count";
    public const string CorrectCount = "correct_count";
    public const string LastReview = "last_review";
    public const string MasteryLevel = "mastery_level";
}
