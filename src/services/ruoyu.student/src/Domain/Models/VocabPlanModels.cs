namespace Ruoyu.Study.Student.Domain.Models;

/// <summary>
/// 词汇学习计划（IKKT4U）。字段与不变量见 ADR-0019 统一语义模型的「产物」表；
/// scope = 有序书段列表（「持续计划」节），每段为 bookId + 可选有序 unitIds（null 表示整书）。
/// </summary>
public sealed class VocabPlanModel
{
    public Guid Id { get; set; }

    public Guid StudentId { get; set; }

    /// <summary>Ordered new-word scope with at least one book for Active plans; each book occurs at most once. Retired rows may be empty.</summary>
    public List<VocabPlanSegment> Segments { get; set; } = [];

    /// <summary>第一个书段的 bookId（兼容单书字段）；赋值只改第一个书段。</summary>
    public string BookId
    {
        get => Segments.Count > 0 ? Segments[0].BookId : string.Empty;
        set => SetFirstSegment(Segments.Count > 0 ? Segments[0] with { BookId = value } : new VocabPlanSegment(value, null));
    }

    /// <summary>第一个书段的有序单元（兼容单书字段）；null 表示整书范围。赋值只改第一个书段。</summary>
    public List<string>? UnitIds
    {
        get => Segments.Count > 0 ? Segments[0].UnitIds : null;
        set => SetFirstSegment(Segments.Count > 0 ? Segments[0] with { UnitIds = value } : new VocabPlanSegment(string.Empty, value));
    }

    /// <summary>Compatibility field name for the daily per-group word limit, 1-200.</summary>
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

    private void SetFirstSegment(VocabPlanSegment segment)
    {
        if (Segments.Count == 0) Segments.Add(segment);
        else Segments[0] = segment;
    }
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

    /// <summary>动作：create / update / adopt / release / end / complete（仅历史）/ reactivate。</summary>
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
    /// <summary>仅存在于历史数据：计划不再因新词学完而结束（ADR-0019「持续计划」）。</summary>
    public const string Complete = "complete";

    /// <summary>一次性迁移把历史 Completed 计划恢复为 Active（ADR-0019「持续计划」）。</summary>
    public const string Reactivate = "reactivate";
}

/// <summary>发起计划操作的主体。教师操作必须携带 teacherId；student 操作的主体是计划归属学生本人。</summary>
public sealed record VocabPlanActor(VocabPlanActorType Type, Guid? TeacherId)
{
    public static VocabPlanActor AsStudent() => new(VocabPlanActorType.Student, null);

    public static VocabPlanActor AsTeacher(Guid teacherId) => new(VocabPlanActorType.Teacher, teacherId);
}
