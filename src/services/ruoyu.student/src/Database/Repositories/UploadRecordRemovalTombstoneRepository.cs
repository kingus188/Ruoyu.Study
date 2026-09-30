using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Database.Repositories;

public class UploadRecordRemovalTombstoneRepository : IUploadRecordRemovalTombstoneRepository
{
    private readonly StudentDbContext _dbContext;

    public UploadRecordRemovalTombstoneRepository(StudentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<UploadRecordRemovalTombstoneModel?> GetByRecordIdAsync(Guid recordId)
    {
        var entity = await _dbContext.Set<UploadRecordRemovalTombstoneEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.RecordId == recordId)
            .ConfigureAwait(false);

        return entity == null ? null : ToModel(entity);
    }

    public async Task AddAsync(UploadRecordRemovalTombstoneModel model)
    {
        var entity = new UploadRecordRemovalTombstoneEntity
        {
            RecordId = model.RecordId,
            RemovedAt = model.RemovedAt,
            RemovedImageCount = model.RemovedImageCount
        };
        await _dbContext.Set<UploadRecordRemovalTombstoneEntity>().AddAsync(entity).ConfigureAwait(false);
    }

    private static UploadRecordRemovalTombstoneModel ToModel(UploadRecordRemovalTombstoneEntity entity) => new()
    {
        RecordId = entity.RecordId,
        RemovedAt = entity.RemovedAt,
        RemovedImageCount = entity.RemovedImageCount
    };
}
