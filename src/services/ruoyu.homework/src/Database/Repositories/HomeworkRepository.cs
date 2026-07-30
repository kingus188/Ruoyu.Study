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
        entity.Title = model.Title;
        entity.Status = model.Status;
        entity.Deadline = model.Deadline;
        entity.UpdatedAt = model.UpdatedAt;
        entity.HomeworkType = model.HomeworkType;
        entity.PeriodDays = model.PeriodDays;
        entity.StartDate = model.StartDate;
        entity.TeacherId = model.TeacherId;
        entity.BatchId = model.BatchId;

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
        string studentId, int subject, int status, int page, int size)
    {
        var query = _dbContext.Homeworks.Where(h => h.StudentId == studentId);

        if (subject > 0) query = query.Where(h => h.Subject == subject);
        if (status > 0) query = query.Where(h => h.Status == status);

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderByDescending(h => h.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync();

        return (items.Adapt<List<HomeworkModel>>(), totalCount);
    }

    /// <summary>
    /// Finds all Homework rows belonging to the same PeriodicCheckIn batch.
    /// New rows use BatchId. Legacy rows use the complete
    /// (teacher_id, title, subject, start_date, period_days) signature.
    /// </summary>
    public async Task<List<HomeworkModel>> GetSiblingsByBatchAsync(HomeworkModel homework)
    {
        // New path: stable batch id groups all student rows created by one request.
        if (homework.BatchId.HasValue)
        {
            var entities = await _dbContext.Homeworks
                .Where(h => h.BatchId == homework.BatchId.Value
                         && h.HomeworkType == HomeworkTypeConstants.PeriodicCheckIn)
                .OrderBy(h => h.StudentId)
                .ToListAsync();
            return entities.Adapt<List<HomeworkModel>>();
        }

        // Legacy fallback: group by the full task configuration signature including subject.
        // Omitting subject would merge distinct assignments that share the same title/dates
        // but target different subjects — so subject is required in the legacy grouping key.
        if (homework.TeacherId == null)
        {
            return new List<HomeworkModel> { homework };
        }

        var teacherId = homework.TeacherId.Value;
        var title = homework.Title;
        var subject = homework.Subject;
        var startDate = homework.StartDate;
        var periodDays = homework.PeriodDays;

        var legacyEntities = await _dbContext.Homeworks
            .Where(h => h.TeacherId == teacherId
                     && h.Title == title
                     && h.Subject == subject
                     && h.StartDate == startDate
                     && h.PeriodDays == periodDays
                     && h.BatchId == null
                     && h.HomeworkType == HomeworkTypeConstants.PeriodicCheckIn)
            .OrderBy(h => h.StudentId)
            .ToListAsync();

        return legacyEntities.Adapt<List<HomeworkModel>>();
    }

    /// <summary>
    /// Lists PeriodicCheckIn batches for a teacher.
    /// A batch represents one assignment request rather than one student row.
    /// New rows group by BatchId; legacy rows use the complete task signature.
    /// Results support subject filtering and stable pagination.
    /// </summary>
    public async Task<(List<PeriodicBatchSummaryModel> Items, int TotalCount)> GetPeriodicBatchesByTeacherAsync(
        Guid teacherId, int subject, int page, int size)
    {
        var query = _dbContext.Homeworks
            .Where(h => h.TeacherId == teacherId
                     && h.HomeworkType == HomeworkTypeConstants.PeriodicCheckIn);

        if (subject > 0) query = query.Where(h => h.Subject == subject);

        // Materialize matching rows, then aggregate by batch key in memory.
        // Grouping in the database would require raw SQL; the per-teacher row count is small
        // (one row per student per task), so in-memory aggregation is acceptable and keeps the
        // query provider portable.
        var rows = await query
            .OrderByDescending(h => h.StartDate)
            .ThenByDescending(h => h.CreatedAt)
            .ThenBy(h => h.Id)
            .ToListAsync();

        // Group key: BatchId when present; otherwise a synthetic key from the full task signature
        // (title, subject, startDate, periodDays). Subject is part of the key so legacy rows that
        // share title/dates but differ in subject are not merged into a single batch.
        var groups = rows
            .Select(h => new
            {
                h.Id,
                h.Title,
                h.Subject,
                h.StartDate,
                h.PeriodDays,
                h.CreatedAt,
                h.StudentId,
                Key = h.BatchId.HasValue
                    ? ((Guid?)h.BatchId.Value, (string?)null, (int?)null, (DateOnly?)null, (int?)null)
                    : ((Guid?)null, h.Title, (int?)h.Subject, (DateOnly?)h.StartDate, (int?)h.PeriodDays),
            })
            .GroupBy(h => h.Key)
            .Select(g =>
            {
                var first = g.OrderBy(h => h.Id).First();
                return new PeriodicBatchSummaryModel
                {
                    BatchId = g.Key.Item1, // BatchId or null for legacy groups
                    RepresentativeHomeworkId = first.Id,
                    Title = first.Title ?? string.Empty,
                    Subject = first.Subject,
                    StartDate = first.StartDate ?? DateOnly.MinValue,
                    PeriodDays = first.PeriodDays ?? 0,
                    CreatedAt = g.Max(h => h.CreatedAt),
                    StudentCount = g
                        .Select(h => h.StudentId)
                        .Where(studentId => !string.IsNullOrWhiteSpace(studentId))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Count(),
                    HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
                };
            })
            .OrderByDescending(b => b.StartDate)
            .ThenByDescending(b => b.CreatedAt)
            .ThenBy(b => b.RepresentativeHomeworkId)
            .ToList();

        var totalCount = groups.Count;
        var items = groups
            .Skip((page - 1) * size)
            .Take(size)
            .ToList();

        return (items, totalCount);
    }
}
