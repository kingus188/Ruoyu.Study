using Qz.Infra.Database.Entity;
using Ruoyu.Study.Student.Infra.Database.Table;

namespace Ruoyu.Study.Student.Infra.Database.Entity;

/// <summary>
/// 学生词汇实体
/// </summary>
[MapTable(Name = StudentVocabularyTable.TableName)]
public class StudentVocabularyEntity
{
    [MapColumn(Name = StudentVocabularyTable.Id, PrimaryKey = true)]
    public string Id { get; set; } = string.Empty;

    [MapColumn(Name = StudentVocabularyTable.StudentId)]
    public string StudentId { get; set; } = string.Empty;

    [MapColumn(Name = StudentVocabularyTable.BookId)]
    public string BookId { get; set; } = string.Empty;

    [MapColumn(Name = StudentVocabularyTable.WordId)]
    public string WordId { get; set; } = string.Empty;

    [MapColumn(Name = StudentVocabularyTable.AddedAt)]
    public DateTime AddedAt { get; set; }

    [MapColumn(Name = StudentVocabularyTable.NextReview)]
    public DateTime NextReview { get; set; }

    [MapColumn(Name = StudentVocabularyTable.ReviewCount)]
    public int ReviewCount { get; set; }

    [MapColumn(Name = StudentVocabularyTable.CorrectCount)]
    public int CorrectCount { get; set; }

    [MapColumn(Name = StudentVocabularyTable.LastReview)]
    public DateTime? LastReview { get; set; }

    [MapColumn(Name = StudentVocabularyTable.MasteryLevel)]
    public int MasteryLevel { get; set; }
}
