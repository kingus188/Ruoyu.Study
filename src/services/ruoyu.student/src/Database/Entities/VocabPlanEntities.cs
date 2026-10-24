using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ruoyu.Study.Student.Database.Entities;

/// <summary>
/// 词汇学习计划实体（IKKT4U）。每个 student_id 至多一行 status=Active（部分唯一索引
/// IX_vocab_plan_student_id_active）。segments 为有序书段的 JSON 数组（范围的唯一来源）；
/// book_id / unit_ids 保留为第一个书段的兼容副本，unit_ids NULL 表示整书范围。
/// </summary>
[Table("vocab_plan")]
public class VocabPlanEntity
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("student_id")]
    public Guid StudentId { get; set; }

    [Column("book_id")]
    [Required]
    public string BookId { get; set; } = string.Empty;

    /// <summary>有序单元 ID 的 JSON 数组；NULL = 整书范围。</summary>
    [Column("unit_ids")]
    public string? UnitIds { get; set; }

    /// <summary>有序书段 JSON 数组（[{"bookId":"…","unitIds":[…]|null}]），计划范围的唯一来源。</summary>
    [Column("segments")]
    [Required]
    public string Segments { get; set; } = "[]";

    [Column("daily_new_words")]
    public int DailyNewWords { get; set; }

    /// <summary>控制权（VocabPlanController，smallint）。</summary>
    [Column("controller")]
    public int Controller { get; set; }

    [Column("controller_teacher_id")]
    public Guid? ControllerTeacherId { get; set; }

    /// <summary>状态（VocabPlanStatus，smallint）。</summary>
    [Column("status")]
    public int Status { get; set; }

    [Column("start_date")]
    public DateOnly StartDate { get; set; }

    [Column("total_words")]
    public int TotalWords { get; set; }

    /// <summary>乐观并发版本号。</summary>
    [Column("version")]
    public int Version { get; set; }

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; }

    [Column("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; }

    public StudentProfileEntity Student { get; set; } = null!;
}

/// <summary>
/// 计划变更记录实体（IKKT4U）。只追加：仓储只提供 Add，不提供更新或删除；
/// 随计划级联删除。
/// </summary>
[Table("vocab_plan_change")]
public class VocabPlanChangeEntity
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("plan_id")]
    public Guid PlanId { get; set; }

    /// <summary>操作主体（VocabPlanActorType，smallint）。</summary>
    [Column("actor_type")]
    public int ActorType { get; set; }

    [Column("actor_teacher_id")]
    public Guid? ActorTeacherId { get; set; }

    /// <summary>create / update / adopt / release / end / complete（仅历史）/ reactivate。</summary>
    [Column("action")]
    [Required]
    public string Action { get; set; } = string.Empty;

    /// <summary>变更前关键字段快照（JSON）；create 时为 NULL。</summary>
    [Column("before_values")]
    public string? BeforeValues { get; set; }

    /// <summary>变更后关键字段快照（JSON）。</summary>
    [Column("after_values")]
    public string? AfterValues { get; set; }

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; }

    public VocabPlanEntity Plan { get; set; } = null!;
}
