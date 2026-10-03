using Ruoyu.Study.Student.Domain.Models;
namespace Ruoyu.Study.Student.Domain.Repositories;

public interface ISourceHandoffRepository
{
    Task<SourceHandoffReceipt?> GetAsync(Guid source, Guid revision, CancellationToken cancellationToken);
    Task<(SourceHandoffReceipt Receipt, bool Created)> ConsumeAsync(Guid source, Guid revision,
        SourceHandoffRequest request, bool enabled, CancellationToken cancellationToken);
}
