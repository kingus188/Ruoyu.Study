using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IReturnedRecordOperationRepository
{
    Task<ReturnedRecordOperationModel?> GetByOperationIdAsync(string operationId);
    Task AddAsync(ReturnedRecordOperationModel model);
}
