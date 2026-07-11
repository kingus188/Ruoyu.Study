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

    /// <summary>
    /// 查找同一任务批次的所有 sibling homework 行（PeriodicCheckIn 多态扩展，ADR-002 D1）。
    /// 批次定位：teacher_id + title + start_date + period_days 相同即为同批次。
    /// 用于 GetStudentsProgressAsync 聚合全部学生进度。
    /// </summary>
    Task<List<HomeworkModel>> GetSiblingsByTaskConfigAsync(HomeworkModel homework);
}
