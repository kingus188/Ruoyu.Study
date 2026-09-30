using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IUploadRecordRemovalTombstoneRepository
{
    Task<UploadRecordRemovalTombstoneModel?> GetByRecordIdAsync(Guid recordId);
    Task AddAsync(UploadRecordRemovalTombstoneModel model);
}
