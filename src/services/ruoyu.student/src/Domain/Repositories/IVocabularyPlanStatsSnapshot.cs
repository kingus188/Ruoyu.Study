using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IVocabularyPlanStatsSnapshot : IAsyncDisposable
{
    IReadOnlyList<VocabPlanModel> Plans { get; }

    /// <summary>被一次性迁移恢复过的计划（无 reactivate 变更的计划不在其中）。</summary>
    IReadOnlyDictionary<Guid, VocabularyPlanReactivation> Reactivations { get; }
    Task<IReadOnlyDictionary<Guid, VocabularyPlanStatsCounts>> ReadCountsAsync(
        IReadOnlyList<VocabularyPlanStatsScope> scopes, CancellationToken cancellationToken = default);
}
