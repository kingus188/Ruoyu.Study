using System;
using System.Threading.Tasks;
using Ruoyu.Study.Homework.Domain.Models;

namespace Ruoyu.Study.Homework.Domain.Repositories;

public interface IHomeworkDetailRepository
{
    Task AddAsync(HomeworkDetailModel model);
    Task<HomeworkDetailModel?> GetByHomeworkIdAsync(Guid homeworkId);
    Task<bool> UpdateAsync(HomeworkDetailModel model);
    Task<bool> DeleteByHomeworkIdAsync(Guid homeworkId);
}
