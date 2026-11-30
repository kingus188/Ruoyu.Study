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

    private static ReturnedRecordOperationModel ToModel(ReturnedRecordOperationEntity entity) => new()
    {
        OperationId = entity.OperationId,
        StudentId = entity.StudentId,
        PayloadDigest = entity.PayloadDigest,
        UploadRecordId = entity.UploadRecordId,
        CreatedAt = entity.CreatedAt
    };
}
