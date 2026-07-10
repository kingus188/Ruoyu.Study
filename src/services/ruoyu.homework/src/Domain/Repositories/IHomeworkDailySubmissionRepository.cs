using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ruoyu.Study.Homework.Domain.Models;

namespace Ruoyu.Study.Homework.Domain.Repositories;

public interface IHomeworkDailySubmissionRepository
{
    Task<HomeworkDailySubmissionModel?> GetAsync(Guid homeworkId, Guid studentId, DateOnly subDate);
    Task<List<HomeworkDailySubmissionModel>> GetByHomeworkAndStudentAsync(Guid homeworkId, Guid studentId);
    Task<List<HomeworkDailySubmissionModel>> GetByHomeworkAsync(Guid homeworkId);
    Task<List<HomeworkDailySubmissionModel>> GetByHomeworkIdsAndStudentAsync(List<Guid> homeworkIds, Guid studentId);
    Task AddAsync(HomeworkDailySubmissionModel model);
    Task UpdateAsync(HomeworkDailySubmissionModel model);
}
