using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IReturnedRecordOperationRepository
{
    Task<ReturnedRecordOperationModel?> GetByOperationIdAsync(string operationId, CancellationToken cancellationToken = default);
    Task AddAsync(ReturnedRecordOperationModel model);
}
