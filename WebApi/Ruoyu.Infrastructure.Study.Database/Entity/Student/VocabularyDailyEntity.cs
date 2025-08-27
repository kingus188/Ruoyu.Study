using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Student;

/// <summary>
/// 学生词汇日统计实体类，记录每日复习量与正确率
/// </summary>
[MapTable(Name = VocabularyDailyTable.TableName)]
public class VocabularyDailyEntity
{
    /// <summary>
    /// 所属单词书 ID
    /// </summary>
    [MapColumn(Name = VocabularyDailyTable.BookId, PrimaryKey = true)]
    public string BookId { get; set; }

    /// <summary>
    /// 统计日期
    /// </summary>
    [MapColumn(Name = VocabularyDailyTable.Date)]
    public DateTime Date { get; set; }

    /// <summary>
    /// 当日复习次数
    /// </summary>
    [MapColumn(Name = VocabularyDailyTable.ReviewCount)]
    public int ReviewCount { get; set; }

    /// <summary>
    /// 当日正确次数
    /// </summary>
    [MapColumn(Name = VocabularyDailyTable.CorrectCount)]
    public int CorrectCount { get; set; }
}