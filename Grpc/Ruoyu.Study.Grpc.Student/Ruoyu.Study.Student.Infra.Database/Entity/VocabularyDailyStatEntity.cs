using Qz.Infra.Database.Entity;
using Ruoyu.Study.Student.Infra.Database.Table;

namespace Ruoyu.Study.Student.Infra.Database.Entity;

/// <summary>
/// 词汇每日统计实体
/// </summary>
[MapTable(Name = VocabularyDailyStatTable.TableName)]
public class VocabularyDailyStatEntity
{
    [MapColumn(Name = VocabularyDailyStatTable.Id, PrimaryKey = true)]
    public string Id { get; set; } = string.Empty;

    [MapColumn(Name = VocabularyDailyStatTable.StudentId)]
    public string StudentId { get; set; } = string.Empty;

    [MapColumn(Name = VocabularyDailyStatTable.BookId)]
    public string BookId { get; set; } = string.Empty;

    [MapColumn(Name = VocabularyDailyStatTable.Date)]
    public string Date { get; set; } = string.Empty;  // yyyy-MM-dd

    [MapColumn(Name = VocabularyDailyStatTable.ReviewCount)]
    public int ReviewCount { get; set; }

    [MapColumn(Name = VocabularyDailyStatTable.CorrectCount)]
    public int CorrectCount { get; set; }
}
