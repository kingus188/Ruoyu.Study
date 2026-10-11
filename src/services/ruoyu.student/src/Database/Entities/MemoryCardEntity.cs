using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ruoyu.Study.Student.Database.Entities;

/// <summary>
/// 词汇学习记忆卡实体（IKKT4S）。卡键 (student_id, word_key, meaning_key)；
/// 行在首次评分时创建，state 不会是 New。
/// </summary>
[Table("vocab_memory_card")]
public class MemoryCardEntity
{
    [Column("student_id")]
    public Guid StudentId { get; set; }

    [Column("word_key")]
    [Required]
    public string WordKey { get; set; } = string.Empty;

    [Column("meaning_key")]
    [Required]
    public string MeaningKey { get; set; } = string.Empty;

    /// <summary>FSRS 调度状态（MemoryCardState）。</summary>
    [Column("state")]
    public int State { get; set; }

    [Column("stability")]
    public double? Stability { get; set; }

    [Column("difficulty")]
    public double? Difficulty { get; set; }

    [Column("due_at")]
    public DateTimeOffset DueAt { get; set; }

    [Column("reps")]
    public int Reps { get; set; }

    [Column("lapses")]
    public int Lapses { get; set; }

    [Column("last_reviewed_at")]
    public DateTimeOffset LastReviewedAt { get; set; }

    [Column("first_learned_at")]
    public DateTimeOffset FirstLearnedAt { get; set; }

    [Column("first_learned_plan_id")]
    public Guid? FirstLearnedPlanId { get; set; }

    /// <summary>学习/重学步骤索引；Review 状态为空。</summary>
    [Column("learning_step")]
    public int? LearningStep { get; set; }

    /// <summary>乐观并发版本号。</summary>
    [Column("version")]
    public int Version { get; set; }

    public StudentProfileEntity Student { get; set; } = null!;
}
