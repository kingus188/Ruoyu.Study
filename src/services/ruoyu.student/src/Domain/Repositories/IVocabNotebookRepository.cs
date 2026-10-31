using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IVocabNotebookRepository
{
    /// <summary>All items of a student, oldest first.</summary>
    Task<List<VocabNotebookItemModel>> ListAsync(Guid studentId, CancellationToken cancellationToken = default);

    Task<VocabNotebookItemModel?> FindAsync(Guid studentId, Guid itemId, CancellationToken cancellationToken = default);

    Task<VocabNotebookItemModel?> FindByKeyAsync(Guid studentId, CardKey key, CancellationToken cancellationToken = default);

    Task AddAsync(VocabNotebookItemModel item, CancellationToken cancellationToken = default);

    Task UpdateAsync(VocabNotebookItemModel item, CancellationToken cancellationToken = default);

    Task RemoveAsync(VocabNotebookItemModel item, CancellationToken cancellationToken = default);
}
