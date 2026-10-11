using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IVocabularyErrorProneSnapshot : IAsyncDisposable
{
    Task<IReadOnlyDictionary<CardKey, VocabularyErrorProneDisplay>> ReadSnapshotsAsync(IReadOnlyList<CardKey> keys,
        DateTimeOffset now, CancellationToken cancellationToken = default);
    bool StudentExists { get; }
    Task<VocabularyHistoryCoverage> ReadCoverageAsync(DateTimeOffset now, DateTimeOffset windowStart, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VocabularyErrorProneRow>> ReadCardsAsync(DateTimeOffset now, DateTimeOffset windowStart, CancellationToken cancellationToken = default);
}
