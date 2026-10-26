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
    Task<(List<HomeworkModel> Items, int TotalCount, Dictionary<int, int> StatusCounts)> GetListAsync(
        string studentId, int subject, int status, int page, int size, HomeworkDateRange range);

    /// <summary>
    /// Finds every Homework row in the same PeriodicCheckIn batch.
    /// BatchId is preferred; legacy rows use
    /// (teacher_id, title, subject, start_date, period_days).
    /// </summary>
    Task<List<HomeworkModel>> GetSiblingsByBatchAsync(HomeworkModel homework);

    /// <summary>
    /// Lists PeriodicCheckIn batches for a teacher with filtering and pagination.
    /// A batch represents one assignment request rather than one student row.
    /// </summary>
    Task<(List<PeriodicBatchSummaryModel> Items, int TotalCount)> GetPeriodicBatchesByTeacherAsync(
        Guid teacherId, int subject, int page, int size);

    Task<(List<TeacherTaskSummaryModel> Items, int TotalCount)> GetStudentTasksAsync(
        string studentId, int subject, int status, string? homeworkType, int page, int size);

    Task<(List<string> Paths, bool HasMore)> GetImageReferencesAsync(int page, int size);

    /// <summary>
    /// Returns every homework row carrying the given VocabularyPlan operation idempotency key,
    /// in creation order.
    /// </summary>
    Task<List<HomeworkModel>> GetByOperationIdAsync(Guid operationId);

    /// <summary>
    /// Returns VocabularyPlan homework rows referencing the given plan ids, deterministically
    /// ordered by (plan id, created at, id).
    /// </summary>
    Task<List<HomeworkModel>> GetByPlanIdsAsync(List<Guid> planIds);
}
