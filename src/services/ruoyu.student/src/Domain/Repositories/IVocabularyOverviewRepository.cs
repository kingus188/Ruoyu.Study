namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IVocabularyOverviewRepository
{
    Task<IVocabularyOverviewSnapshot> OpenAsync(Guid studentId, CancellationToken cancellationToken = default);
}
