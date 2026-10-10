namespace Ruoyu.Study.Student.Domain.Models;

/// <summary>
/// 词汇学习计划（IKKT4U）。字段与不变量见 ADR-0019 统一语义模型的「产物」表；
/// scope = bookId + 可选有序 unitIds（null 表示整书）。
/// </summary>
public sealed class VocabPlanModel
{
    public Guid Id { get; set; }

    public Guid StudentId { get; set; }

    public string BookId { get; set; } = string.Empty;

    /// <summary>有序单元过滤，保持调用方给定顺序；null 表示整书范围。</summary>
    public List<string>? UnitIds { get; set; }

    /// <summary>每日新词数量，1–200。</summary>
    public int DailyNewWords { get; set; }

    public VocabPlanController Controller { get; set; }

    /// <summary>controller=Teacher 时的控制教师；Student 控制时为 null。</summary>
    public Guid? ControllerTeacherId { get; set; }

    public VocabPlanStatus Status { get; set; }

    /// <summary>计划开始日期（学生本地日历；创建入口未携带时区时取 UTC 当日）。</summary>
    public DateOnly StartDate { get; set; }

    /// <summary>范围内去重单词数（创建或改范围时快照，不随词库内容实时变化）。</summary>
    public int TotalWords { get; set; }

    /// <summary>乐观并发版本号；每次成功修改 +1。</summary>
    public int Version { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>
/// 计划变更记录（只追加）。actor 为发起操作的 student（计划归属学生）或 teacher（含教师 ID）。
/// </summary>
public sealed class VocabPlanChangeModel
{
    public Guid Id { get; set; }

    public Guid PlanId { get; set; }

    public VocabPlanActorType ActorType { get; set; }

    /// <summary>actor=Teacher 时的教师 ID。</summary>
    public Guid? ActorTeacherId { get; set; }

    /// <summary>动作：create / update / adopt / release / end / complete。</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>变更前的关键字段快照（JSON）；create 时为 null。</summary>
    public string? BeforeValues { get; set; }

    /// <summary>变更后的关键字段快照（JSON）；end 时可为 null。</summary>
    public string? AfterValues { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>计划的变更动作常量。</summary>
public static class VocabPlanChangeActions
{
    public const string Create = "create";
    public const string Update = "update";
    public const string Adopt = "adopt";
    public const string Release = "release";
    public const string End = "end";
    public const string Complete = "complete";
}

/// <summary>发起计划操作的主体。教师操作必须携带 teacherId；student 操作的主体是计划归属学生本人。</summary>
public sealed record VocabPlanActor(VocabPlanActorType Type, Guid? TeacherId)
{
    public static VocabPlanActor AsStudent() => new(VocabPlanActorType.Student, null);

    public static VocabPlanActor AsTeacher(Guid teacherId) => new(VocabPlanActorType.Teacher, teacherId);
}
