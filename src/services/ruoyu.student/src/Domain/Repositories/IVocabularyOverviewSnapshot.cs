using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

// All reads belong to one read-only repeatable-read database snapshot.
public interface IVocabularyOverviewSnapshot : IAsyncDisposable
{
    bool StudentExists { get; }
    VocabPlanModel? ActivePlan { get; }
    Task<IReadOnlyList<MemoryCardModel>> ReadCardsAsync(CancellationToken cancellationToken = default);
}
