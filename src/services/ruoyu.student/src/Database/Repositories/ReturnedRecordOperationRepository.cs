using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Database.Repositories;

public class ReturnedRecordOperationRepository : IReturnedRecordOperationRepository
{
    private readonly StudentDbContext _dbContext;

    public ReturnedRecordOperationRepository(StudentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ReturnedRecordOperationModel?> GetByOperationIdAsync(string operationId, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Set<ReturnedRecordOperationEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.OperationId == operationId, cancellationToken)
            .ConfigureAwait(false);

        return entity == null ? null : ToModel(entity);
    }

    public async Task AddAsync(ReturnedRecordOperationModel model)
    {
        var entity = new ReturnedRecordOperationEntity
        {
            OperationId = model.OperationId,
            StudentId = model.StudentId,
            PayloadDigest = model.PayloadDigest,
            UploadRecordId = model.UploadRecordId,
            CreatedAt = model.CreatedAt
        };
        await _dbContext.Set<ReturnedRecordOperationEntity>().AddAsync(entity).ConfigureAwait(false);
    }

    private static ReturnedRecordOperationModel ToModel(ReturnedRecordOperationEntity entity) => new()
    {
        OperationId = entity.OperationId,
        StudentId = entity.StudentId,
        PayloadDigest = entity.PayloadDigest,
        UploadRecordId = entity.UploadRecordId,
        CreatedAt = entity.CreatedAt
    };
}
