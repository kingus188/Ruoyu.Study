namespace Ruoyu.Study.Student.Domain.Models;

/// <summary>历史 Completed 计划被恢复的时刻：最后一次 complete 变更与其后的 reactivate 变更（UTC）。</summary>
public sealed record VocabularyPlanReactivation(DateTimeOffset CompletedAt, DateTimeOffset ReactivatedAt);
