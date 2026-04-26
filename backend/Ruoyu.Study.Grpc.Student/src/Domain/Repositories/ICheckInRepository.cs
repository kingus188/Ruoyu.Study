using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

public interface ICheckInRepository
{
    Task AddAsync(CheckInModel model);
    Task AddRangeAsync(List<CheckInItemModel> models);
    Task<CheckInModel?> GetByStudentAndDateAsync(string studentId, string date);
    Task<CheckInModel?> GetByIdAsync(Guid id);
    Task<CheckInItemModel?> GetItemByIdAsync(Guid itemId);
    Task<List<CheckInModel>> GetCompletedByStudentAsync(string studentId);
    Task<List<CheckInModel>> GetByStudentMonthAsync(string studentId, string startDate, string endDate);
    Task<List<CheckInItemModel>> GetItemsByCheckInIdsAsync(List<Guid> checkInIds);
    Task<List<CheckInItemModel>> GetItemsByCheckInIdAsync(Guid checkInId);
    Task<bool> UpdateAsync(CheckInModel model);
    Task<bool> UpdateItemAsync(CheckInItemModel model);
    Task<int> GetUncompletedItemCountAsync(Guid checkInId);
}
