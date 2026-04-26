using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Database.Repositories;

internal class CheckInRepository : ICheckInRepository
{
    private readonly StudentDbContext _dbContext;

    public CheckInRepository(StudentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(CheckInModel model)
    {
        var entity = new CheckInEntity
        {
            Id = model.Id,
            StudentId = model.StudentId,
            Date = model.Date,
            IsCompleted = model.IsCompleted,
            CreatedAt = model.CreatedAt
        };
        await _dbContext.CheckIns.AddAsync(entity).ConfigureAwait(false);
    }

    public async Task AddRangeAsync(List<CheckInItemModel> models)
    {
        var entities = models.Select(m => new CheckInItemEntity
        {
            Id = m.Id,
            CheckInId = m.CheckInId,
            Type = m.Type,
            IsCompleted = m.IsCompleted,
            CompletedAt = m.CompletedAt
        }).ToList();
        await _dbContext.CheckInItems.AddRangeAsync(entities).ConfigureAwait(false);
    }

    public async Task<CheckInModel?> GetByStudentAndDateAsync(string studentId, string date)
    {
        var entity = await _dbContext.CheckIns
            .FirstOrDefaultAsync(c => c.StudentId == studentId && c.Date == date).ConfigureAwait(false);

        if (entity == null) return null;

        return new CheckInModel
        {
            Id = entity.Id,
            StudentId = entity.StudentId,
            Date = entity.Date,
            IsCompleted = entity.IsCompleted,
            CreatedAt = entity.CreatedAt
        };
    }

    public async Task<CheckInModel?> GetByIdAsync(Guid id)
    {
        var entity = await _dbContext.CheckIns.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id).ConfigureAwait(false);
        if (entity == null) return null;

        return new CheckInModel
        {
            Id = entity.Id,
            StudentId = entity.StudentId,
            Date = entity.Date,
            IsCompleted = entity.IsCompleted,
            CreatedAt = entity.CreatedAt
        };
    }

    public async Task<CheckInItemModel?> GetItemByIdAsync(Guid itemId)
    {
        var entity = await _dbContext.CheckInItems.FindAsync(itemId).ConfigureAwait(false);
        if (entity == null) return null;

        return new CheckInItemModel
        {
            Id = entity.Id,
            CheckInId = entity.CheckInId,
            Type = entity.Type,
            IsCompleted = entity.IsCompleted,
            CompletedAt = entity.CompletedAt
        };
    }

    public async Task<List<CheckInModel>> GetCompletedByStudentAsync(string studentId)
    {
        var entities = await _dbContext.CheckIns
            .Where(c => c.StudentId == studentId && c.IsCompleted)
            .OrderByDescending(c => c.Date)
            .ToListAsync().ConfigureAwait(false);

        return entities.Select(e => new CheckInModel
        {
            Id = e.Id,
            StudentId = e.StudentId,
            Date = e.Date,
            IsCompleted = e.IsCompleted,
            CreatedAt = e.CreatedAt
        }).ToList();
    }

    public async Task<List<CheckInModel>> GetByStudentMonthAsync(string studentId, string startDate, string endDate)
    {
        var entities = await _dbContext.CheckIns
            .Where(c => c.StudentId == studentId && c.Date.CompareTo(startDate) >= 0 && c.Date.CompareTo(endDate) <= 0)
            .ToListAsync().ConfigureAwait(false);

        return entities.Select(e => new CheckInModel
        {
            Id = e.Id,
            StudentId = e.StudentId,
            Date = e.Date,
            IsCompleted = e.IsCompleted,
            CreatedAt = e.CreatedAt
        }).ToList();
    }

    public async Task<List<CheckInItemModel>> GetItemsByCheckInIdsAsync(List<Guid> checkInIds)
    {
        var entities = await _dbContext.CheckInItems
            .Where(i => checkInIds.Contains(i.CheckInId))
            .ToListAsync().ConfigureAwait(false);

        return entities.Select(e => new CheckInItemModel
        {
            Id = e.Id,
            CheckInId = e.CheckInId,
            Type = e.Type,
            IsCompleted = e.IsCompleted,
            CompletedAt = e.CompletedAt
        }).ToList();
    }

    public async Task<List<CheckInItemModel>> GetItemsByCheckInIdAsync(Guid checkInId)
    {
        var entities = await _dbContext.CheckInItems
            .Where(i => i.CheckInId == checkInId)
            .ToListAsync().ConfigureAwait(false);

        return entities.Select(e => new CheckInItemModel
        {
            Id = e.Id,
            CheckInId = e.CheckInId,
            Type = e.Type,
            IsCompleted = e.IsCompleted,
            CompletedAt = e.CompletedAt
        }).ToList();
    }

    public async Task<bool> UpdateAsync(CheckInModel model)
    {
        var entity = await _dbContext.CheckIns.FindAsync(model.Id).ConfigureAwait(false);
        if (entity == null) return false;

        entity.IsCompleted = model.IsCompleted;
        _dbContext.Entry(entity).State = EntityState.Modified;
        return true;
    }

    public async Task<bool> UpdateItemAsync(CheckInItemModel model)
    {
        var entity = await _dbContext.CheckInItems.FindAsync(model.Id).ConfigureAwait(false);
        if (entity == null) return false;

        entity.IsCompleted = model.IsCompleted;
        entity.CompletedAt = model.CompletedAt;
        _dbContext.Entry(entity).State = EntityState.Modified;
        return true;
    }

    public async Task<int> GetUncompletedItemCountAsync(Guid checkInId)
    {
        return await _dbContext.CheckInItems
            .CountAsync(i => i.CheckInId == checkInId && !i.IsCompleted).ConfigureAwait(false);
    }
}
