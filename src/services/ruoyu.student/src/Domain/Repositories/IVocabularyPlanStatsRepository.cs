namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IVocabularyPlanStatsRepository
{
    Task<IVocabularyPlanStatsSnapshot> OpenAsync(IReadOnlyList<Guid> planIds, CancellationToken cancellationToken = default);
}
