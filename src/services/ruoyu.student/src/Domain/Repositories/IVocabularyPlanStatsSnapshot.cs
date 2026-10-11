using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IVocabularyPlanStatsSnapshot : IAsyncDisposable
{
    IReadOnlyList<VocabPlanModel> Plans { get; }
    Task<IReadOnlyDictionary<Guid, VocabularyPlanStatsCounts>> ReadCountsAsync(
        IReadOnlyList<VocabularyPlanStatsScope> scopes, CancellationToken cancellationToken = default);
}
