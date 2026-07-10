using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Homework.Database.Entities;
using Ruoyu.Study.Homework.Domain.Models;
using Ruoyu.Study.Homework.Domain.Repositories;
using Mapster;

namespace Ruoyu.Study.Homework.Database.Repositories;

public class HomeworkRepository : IHomeworkRepository
{
    private readonly HomeworkDbContext _dbContext;

    public HomeworkRepository(HomeworkDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(HomeworkModel model)
    {
        var entity = model.Adapt<HomeworkEntity>();
        await _dbContext.Homeworks.AddAsync(entity);
    }

    public async Task<HomeworkModel?> GetByIdAsync(Guid id)
    {
        var entity = await _dbContext.Homeworks.FindAsync(id);
        return entity?.Adapt<HomeworkModel>();
    }

    public async Task<bool> UpdateAsync(HomeworkModel model)
    {
        var entity = await _dbContext.Homeworks.FindAsync(model.Id);
        if (entity == null) return false;

        entity.StudentId = model.StudentId;
        entity.Subject = model.Subject;
        entity.Grade = model.Grade;
        entity.Title = model.Title;
        entity.Status = model.Status;
        entity.Deadline = model.Deadline;
        entity.UpdatedAt = model.UpdatedAt;
        entity.HomeworkType = model.HomeworkType;
        entity.PeriodMode = model.PeriodMode;
        entity.PeriodDays = model.PeriodDays;
        entity.WindowDays = model.WindowDays;
        entity.StartDate = model.StartDate;
        entity.ScoringModel = model.ScoringModel;
        entity.TeacherId = model.TeacherId;

        _dbContext.Homeworks.Update(entity);
        return true;
    }

    public void Remove(HomeworkModel model)
    {
        var tracked = _dbContext.Homeworks.Local.FirstOrDefault(e => e.Id == model.Id);
        if (tracked != null)
        {
            _dbContext.Homeworks.Remove(tracked);
        }
        else
        {
            var entity = model.Adapt<HomeworkEntity>();
            _dbContext.Homeworks.Remove(entity);
        }
    }

    public async Task<(List<HomeworkModel> Items, int TotalCount)> GetListAsync(
        string studentId, int subject, int grade, int status, int page, int size)
    {
        var query = _dbContext.Homeworks.Where(h => h.StudentId == studentId);

        if (subject > 0) query = query.Where(h => h.Subject == subject);
        if (grade > 0) query = query.Where(h => h.Grade == grade);
        if (status > 0) query = query.Where(h => h.Status == status);

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderByDescending(h => h.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync();

        return (items.Adapt<List<HomeworkModel>>(), totalCount);
    }
}
