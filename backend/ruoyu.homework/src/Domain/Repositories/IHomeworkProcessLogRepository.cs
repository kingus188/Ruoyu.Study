using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ruoyu.Study.Homework.Domain.Models;

namespace Ruoyu.Study.Homework.Domain.Repositories;

public interface IHomeworkProcessLogRepository
{
    Task AddAsync(HomeworkProcessLogModel model);
    Task<List<HomeworkProcessLogModel>> GetByHomeworkIdAsync(Guid homeworkId);
    Task RemoveByHomeworkIdAsync(Guid homeworkId);
}
