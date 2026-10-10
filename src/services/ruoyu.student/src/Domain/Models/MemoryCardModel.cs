namespace Ruoyu.Study.Student.Domain.Models;

/// <summary>
/// 记忆卡领域模型（ADR-0019「记忆卡 Card」）。
/// 卡键只由 (StudentId, WordKey, MeaningKey) 决定；WordKey/MeaningKey 由调用方
/// 传入 Lexarbor 的 normalizedWord/meaningKey 原值，本服务不再规范化。
/// New 卡（未评分）Stability/Difficulty/LearningStep/LastReviewedAt 为空；
/// 持久化行在首次评分时创建，因此库中状态不会是 New。
/// </summary>
public sealed class MemoryCardModel
{
    public required Guid StudentId { get; init; }

    public required string WordKey { get; init; }

    public required string MeaningKey { get; init; }

    public MemoryCardState State { get; set; }

    /// <summary>FSRS 稳定性，单位：天。New 卡为空。</summary>
    public double? Stability { get; set; }

    /// <summary>FSRS 难度，范围 [1, 10]。New 卡为空。</summary>
    public double? Difficulty { get; set; }

    /// <summary>下次到期时间（UTC）。</summary>
    public DateTimeOffset DueAt { get; set; }

    /// <summary>累计评分次数。</summary>
    public int Reps { get; set; }

    /// <summary>复习卡遗忘（Review 状态评 Again）次数。</summary>
    public int Lapses { get; set; }

    /// <summary>最近一次评分时间（UTC）。New 卡为空。</summary>
    public DateTimeOffset? LastReviewedAt { get; set; }

    /// <summary>首次学习（首次评分）时间（UTC）。</summary>
    public DateTimeOffset FirstLearnedAt { get; set; }

    /// <summary>首次学习时所属的计划，之后评分不覆盖。</summary>
    public Guid? FirstLearnedPlanId { get; set; }

    /// <summary>学习/重学步骤索引；Review 状态为空。</summary>
    public int? LearningStep { get; set; }

    /// <summary>乐观并发版本号。</summary>
    public int Version { get; set; }
}
