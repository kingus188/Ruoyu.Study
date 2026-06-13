using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ruoyu.Study.Homework.Domain.Models;

namespace Ruoyu.Study.Homework.Domain.Repositories;

public interface IHomeworkRepository
{
    Task AddAsync(HomeworkModel entity);
    Task<HomeworkModel?> GetByIdAsync(Guid id);
    Task<bool> UpdateAsync(HomeworkModel model);
    void Remove(HomeworkModel entity);
    Task<(List<HomeworkModel> Items, int TotalCount)> GetListAsync(
        string studentId, int subject, int grade, int status, int page, int size);
}
