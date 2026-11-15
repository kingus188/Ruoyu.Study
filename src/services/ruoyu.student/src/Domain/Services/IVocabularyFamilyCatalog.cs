using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Services;

public interface IVocabularyFamilyCatalog
{
    Task<IReadOnlyList<VocabularyFamilyRelation>> GetFamilyAsync(string wordId, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<string, IReadOnlyList<VocabularyFamilyRelation>>> LookupFamiliesAsync(
        IReadOnlyList<string> wordIds, CancellationToken cancellationToken);
}
