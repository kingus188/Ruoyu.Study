namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IVocabularyWordListRepository
{
    Task<IVocabularyWordListSnapshot> OpenAsync(Guid studentId, CancellationToken cancellationToken = default);
}
