using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Student;

/// <summary>
/// 学生词汇表实体类，记录学生个人单词学习与复习进度
/// </summary>
[MapTable(Name = VocabularyTable.TableName)]
public class VocabularyEntity
{
    /// <summary>
    /// 主键 ID
    /// </summary>
    [MapColumn(Name = VocabularyTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    /// <summary>
    /// 所属单词书 ID
    /// </summary>
    [MapColumn(Name = VocabularyTable.BookId)]
    public string BookId { get; set; }

    /// <summary>
    /// 单词 ID（关联公共词库）
    /// </summary>
    [MapColumn(Name = VocabularyTable.WordId)]
    public string WordId { get; set; }

    /// <summary>
    /// 加入词库时间（UTC）
    /// </summary>
    [MapColumn(Name = VocabularyTable.AddedAt)]
    public DateTime AddedAt { get; set; }

    /// <summary>
    /// 下次复习时间（UTC）
    /// </summary>
    [MapColumn(Name = VocabularyTable.NextReview)]
    public DateTime NextReview { get; set; }

    /// <summary>
    /// 复习总次数
    /// </summary>
    [MapColumn(Name = VocabularyTable.ReviewCount)]
    public int ReviewCount { get; set; }

    /// <summary>
    /// 正确回答次数
    /// </summary>
    [MapColumn(Name = VocabularyTable.CorrectCount)]
    public int CorrectCount { get; set; }

    /// <summary>
    /// 上次复习时间（UTC），可为空
    /// </summary>
    [MapColumn(Name = VocabularyTable.LastReview)]
    public DateTime? LastReview { get; set; }
}