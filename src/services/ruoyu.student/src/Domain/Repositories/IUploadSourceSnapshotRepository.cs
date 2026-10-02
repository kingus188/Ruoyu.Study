using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IUploadSourceSnapshotRepository
{
    Task<(UploadSourceSnapshotModel Snapshot, bool Created)> AcquireAsync(Guid sourceId, Guid revision,
        string subject, CancellationToken cancellationToken);
    Task<UploadSourceSnapshotModel?> GetAsync(Guid sourceId, Guid revision, CancellationToken cancellationToken);
}
