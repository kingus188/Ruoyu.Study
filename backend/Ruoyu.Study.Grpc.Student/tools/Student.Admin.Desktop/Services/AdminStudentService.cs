using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Entities;

namespace Ruoyu.Study.Student.Admin.Desktop.Services;

internal class AdminStudentService
{
    private readonly StudentDbContext _dbContext;

    public AdminStudentService(StudentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<StudentListItem>> GetStudentsAsync(string? nameFilter = null, int? gradeFilter = null, int page = 1, int pageSize = 20)
    {
        var query = _dbContext.StudentProfiles.AsQueryable();

        if (!string.IsNullOrWhiteSpace(nameFilter))
            query = query.Where(s => s.Name.Contains(nameFilter));

        if (gradeFilter.HasValue)
            query = query.Where(s => s.Grade == gradeFilter.Value);

        query = query.OrderByDescending(s => s.CreatedAt);

        var totalCount = await query.CountAsync().ConfigureAwait(false);
        var entities = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync().ConfigureAwait(false);

        var studentIds = entities.Select(e => e.Id).ToList();
        var mappingCounts = await _dbContext.StudentUserMappings
            .Where(m => studentIds.Contains(m.StudentId))
            .GroupBy(m => m.StudentId)
            .Select(g => new { StudentId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.StudentId, x => x.Count).ConfigureAwait(false);

        return entities.Select(e => new StudentListItem
        {
            Id = e.Id,
            Name = e.Name,
            Grade = e.Grade,
            UserCount = mappingCounts.GetValueOrDefault(e.Id, 0),
            CreatedAt = e.CreatedAt
        }).ToList();
    }

    public async Task<int> GetStudentCountAsync(string? nameFilter = null, int? gradeFilter = null)
    {
        var query = _dbContext.StudentProfiles.AsQueryable();

        if (!string.IsNullOrWhiteSpace(nameFilter))
            query = query.Where(s => s.Name.Contains(nameFilter));

        if (gradeFilter.HasValue)
            query = query.Where(s => s.Grade == gradeFilter.Value);

        return await query.CountAsync().ConfigureAwait(false);
    }

    public async Task<StudentProfileEntity?> GetStudentByIdAsync(Guid id)
    {
        return await _dbContext.StudentProfiles.FindAsync(id).ConfigureAwait(false);
    }

    public async Task<List<string>> GetUserIdsByStudentIdAsync(Guid studentId)
    {
        return await _dbContext.StudentUserMappings
            .Where(m => m.StudentId == studentId)
            .Select(m => m.UserId)
            .ToListAsync().ConfigureAwait(false);
    }

    public async Task<StudentProfileEntity> CreateStudentAsync(string name, int grade, List<string> userIds)
    {
        var entity = new StudentProfileEntity
        {
            Id = Guid.NewGuid(),
            Name = name,
            Grade = grade,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _dbContext.StudentProfiles.AddAsync(entity).ConfigureAwait(false);

        var mappings = userIds.Select(uid => new StudentUserMappingEntity
        {
            StudentId = entity.Id,
            UserId = uid
        }).ToList();

        await _dbContext.StudentUserMappings.AddRangeAsync(mappings).ConfigureAwait(false);
        await _dbContext.SaveChangesAsync().ConfigureAwait(false);

        return entity;
    }

    public async Task<bool> UpdateStudentAsync(Guid id, string name, int grade, List<string>? userIds = null)
    {
        var entity = await _dbContext.StudentProfiles.FindAsync(id).ConfigureAwait(false);
        if (entity == null) return false;

        entity.Name = name;
        entity.Grade = grade;
        entity.UpdatedAt = DateTime.UtcNow;

        if (userIds != null)
        {
            var existingMappings = await _dbContext.StudentUserMappings
                .Where(m => m.StudentId == id)
                .ToListAsync().ConfigureAwait(false);
            _dbContext.StudentUserMappings.RemoveRange(existingMappings);

            var newMappings = userIds.Select(uid => new StudentUserMappingEntity
            {
                StudentId = id,
                UserId = uid
            }).ToList();
            await _dbContext.StudentUserMappings.AddRangeAsync(newMappings).ConfigureAwait(false);
        }

        await _dbContext.SaveChangesAsync().ConfigureAwait(false);
        return true;
    }

    public async Task<bool> DeleteStudentAsync(Guid id)
    {
        var entity = await _dbContext.StudentProfiles.FindAsync(id).ConfigureAwait(false);
        if (entity == null) return false;

        var mappings = await _dbContext.StudentUserMappings
            .Where(m => m.StudentId == id)
            .ToListAsync().ConfigureAwait(false);
        _dbContext.StudentUserMappings.RemoveRange(mappings);

        _dbContext.StudentProfiles.Remove(entity);
        await _dbContext.SaveChangesAsync().ConfigureAwait(false);
        return true;
    }

    public async Task<bool> LinkUserAsync(Guid studentId, string userId)
    {
        var exists = await _dbContext.StudentUserMappings
            .AnyAsync(m => m.StudentId == studentId && m.UserId == userId).ConfigureAwait(false);
        if (exists) return true;

        var studentExists = await _dbContext.StudentProfiles.AnyAsync(s => s.Id == studentId).ConfigureAwait(false);
        if (!studentExists) return false;

        await _dbContext.StudentUserMappings.AddAsync(new StudentUserMappingEntity
        {
            StudentId = studentId,
            UserId = userId
        }).ConfigureAwait(false);
        await _dbContext.SaveChangesAsync().ConfigureAwait(false);
        return true;
    }

    public async Task<bool> UnlinkUserAsync(Guid studentId, string userId)
    {
        var mapping = await _dbContext.StudentUserMappings
            .FirstOrDefaultAsync(m => m.StudentId == studentId && m.UserId == userId).ConfigureAwait(false);
        if (mapping == null) return false;

        var count = await _dbContext.StudentUserMappings
            .CountAsync(m => m.StudentId == studentId).ConfigureAwait(false);
        if (count <= 1) return false;

        _dbContext.StudentUserMappings.Remove(mapping);
        await _dbContext.SaveChangesAsync().ConfigureAwait(false);
        return true;
    }

    public async Task<List<StudentListItem>> GetStudentsByUserIdAsync(string userId)
    {
        var studentIds = await _dbContext.StudentUserMappings
            .Where(m => m.UserId == userId)
            .Select(m => m.StudentId)
            .ToListAsync().ConfigureAwait(false);

        var entities = await _dbContext.StudentProfiles
            .Where(s => studentIds.Contains(s.Id))
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync().ConfigureAwait(false);

        var mappingCounts = await _dbContext.StudentUserMappings
            .Where(m => studentIds.Contains(m.StudentId))
            .GroupBy(m => m.StudentId)
            .Select(g => new { StudentId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.StudentId, x => x.Count).ConfigureAwait(false);

        return entities.Select(e => new StudentListItem
        {
            Id = e.Id,
            Name = e.Name,
            Grade = e.Grade,
            UserCount = mappingCounts.GetValueOrDefault(e.Id, 0),
            CreatedAt = e.CreatedAt
        }).ToList();
    }

    public async Task<bool> TestConnectionAsync()
    {
        try
        {
            return await _dbContext.Database.CanConnectAsync().ConfigureAwait(false);
        }
        catch
        {
            return false;
        }
    }
}

internal class StudentListItem
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Grade { get; set; }
    public int UserCount { get; set; }
    public DateTime CreatedAt { get; set; }
}
