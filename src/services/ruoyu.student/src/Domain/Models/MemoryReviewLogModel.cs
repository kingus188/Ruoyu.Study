namespace Ruoyu.Study.Student.Domain.Models;

/// <summary>
/// 记忆卡评分日志领域模型：每次评分追加一行，记录评分前后的核心 FSRS 值，
/// 用于后续按历史数据优化参数与统计易错词。日志只在学生级联删除时移除。
/// </summary>
public sealed class MemoryReviewLogModel
{
    public required Guid StudentId { get; init; }

    public required string WordKey { get; init; }

    public required string MeaningKey { get; init; }

    public ReviewRating Rating { get; init; }

    /// <summary>评分时间（UTC）。</summary>
    public required DateTimeOffset ReviewedAt { get; init; }

    /// <summary>Actual input state; null for historical logs without state evidence.</summary>
    public MemoryCardState? StateBefore { get; init; }

    /// <summary>Actual scheduled result state; null for historical logs without state evidence.</summary>
    public MemoryCardState? StateAfter { get; init; }

    public double? StabilityBefore { get; init; }

    public double? DifficultyBefore { get; init; }

    /// <summary>评分前到期时间；首次评分（建卡）为空。</summary>
    public DateTimeOffset? DueBefore { get; init; }

    public double StabilityAfter { get; init; }

    public double DifficultyAfter { get; init; }

    public DateTimeOffset DueAfter { get; init; }

    /// <summary>距上一次评分经过的天数（向下取整），首次评分为 0。</summary>
    public int ElapsedDays { get; init; }
}
