using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Ruoyu.Study.QuestionBank.Database;
using Ruoyu.Study.QuestionBank.Database.Entity;

namespace Ruoyu.Study.QuestionBank.Domain.Services;

public interface IKnowledgeService
{
    Task<(bool success, bool isDuplicate)> AddAsync(Knowledge entity, string userId);
    Task<(bool success, bool isReferenced)> DeleteAsync(string id);
    Task<(bool success, bool isReferenced)> UpdateAsync(Knowledge entity, string userId);
    Task<Knowledge?> GetAsync(string id);
    Task<List<Knowledge>> GetAsync(List<string> ids);
    Task<bool> ExistAsync(string name);
    Task<List<Knowledge>> GetLikeAsync(string name);
    Task<List<Knowledge>> GetChildrenAsync(string? parentId);
    Task<(List<Knowledge> items, int totalPages, int totalCount)> GetAllAsync(int pageNumber, int pageSize);
    Task<(List<Knowledge> items, int totalPages, int totalCount)> GetByGradeAndSubjectAsync(int grade, int subject, int pageNumber, int pageSize);
}

public class KnowledgeService : IKnowledgeService
{
    private readonly QuestionBankDbContext _dbContext;
    private readonly IMemoryCache? _cache;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public KnowledgeService(QuestionBankDbContext dbContext, IMemoryCache? cache = null)
    {
        _dbContext = dbContext;
        _cache = cache;
    }

    public async Task<(bool success, bool isDuplicate)> AddAsync(Knowledge entity, string userId)
    {
        var isDuplicate = await ExistAsync(entity.Name);
        if (isDuplicate)
        {
            return (false, true);
        }

        entity.Id = Guid.NewGuid().ToString();
        entity.CreatedBy = userId;
        entity.CreatedAt = DateTime.UtcNow;

        _dbContext.Knowledges.Add(entity);
        await _dbContext.SaveChangesAsync();
        return (true, false);
    }

    public async Task<(bool success, bool isReferenced)> DeleteAsync(string id)
    {
        var existedEntity = await GetAsync(id);
        if (existedEntity == null)
        {
            return (false, false);
        }

        if (existedEntity.IsReferenced)
        {
            return (false, true);
        }

        _dbContext.Knowledges.Remove(existedEntity);
        await _dbContext.SaveChangesAsync();
        return (true, false);
    }

    public async Task<(bool success, bool isReferenced)> UpdateAsync(Knowledge entity, string userId)
    {
        var existedEntity = await GetAsync(entity.Id);
        if (existedEntity == null)
        {
            return (false, false);
        }

        if (existedEntity.IsReferenced)
        {
            return (false, true);
        }

        if (entity.ParentId != existedEntity.ParentId)
            existedEntity.ParentId = entity.ParentId;

        if (!string.IsNullOrEmpty(entity.Name) && entity.Name != existedEntity.Name)
            existedEntity.Name = entity.Name;

        if (entity.Description != existedEntity.Description)
            existedEntity.Description = entity.Description;

        if (entity.Subject != existedEntity.Subject)
            existedEntity.Subject = entity.Subject;

        if (entity.Grade != existedEntity.Grade)
            existedEntity.Grade = entity.Grade;

        existedEntity.UpdatedBy = userId;
        existedEntity.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();
        return (true, false);
    }

    public async Task<Knowledge?> GetAsync(string id)
    {
        return await _dbContext.Knowledges.FindAsync(id);
    }

    public async Task<List<Knowledge>> GetAsync(List<string> ids)
    {
        return await _dbContext.Knowledges
            .Where(k => ids.Contains(k.Id))
            .ToListAsync();
    }

    public async Task<bool> ExistAsync(string name)
    {
        return await _dbContext.Knowledges.AnyAsync(k => k.Name == name);
    }

    public async Task<List<Knowledge>> GetLikeAsync(string name)
    {
        return await _dbContext.Knowledges
            .Where(k => EF.Functions.ILike(k.Name, $"%{name}%"))
            .ToListAsync();
    }

    public async Task<List<Knowledge>> GetChildrenAsync(string? parentId)
    {
        var cacheKey = $"knowledge_children_{parentId ?? "root"}";

        if (_cache != null && !string.IsNullOrEmpty(parentId))
        {
            if (_cache.TryGetValue(cacheKey, out List<Knowledge>? cached))
                return cached ?? new List<Knowledge>();
        }

        var query = _dbContext.Knowledges.AsQueryable();

        if (string.IsNullOrEmpty(parentId))
        {
            query = query.Where(k => k.ParentId == null);
        }
        else
        {
            query = query.Where(k => k.ParentId == parentId);
        }

        var result = await query.ToListAsync();

        if (_cache != null && !string.IsNullOrEmpty(parentId))
        {
            _cache.Set(cacheKey, result, CacheDuration);
        }

        return result;
    }

    public async Task<(List<Knowledge> items, int totalPages, int totalCount)> GetAllAsync(int pageNumber, int pageSize)
    {
        var cacheKey = $"knowledge_all_{pageNumber}_{pageSize}";

        if (_cache != null)
        {
            if (_cache.TryGetValue(cacheKey, out List<Knowledge>? cached))
                return (cached ?? new List<Knowledge>(), 0, 0);
        }

        var totalCount = await _dbContext.Knowledges.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

        var items = await _dbContext.Knowledges
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        if (_cache != null)
        {
            _cache.Set(cacheKey, items, CacheDuration);
        }

        return (items, totalPages, totalCount);
    }

    public async Task<(List<Knowledge> items, int totalPages, int totalCount)> GetByGradeAndSubjectAsync(
        int grade, int subject, int pageNumber, int pageSize)
    {
        var cacheKey = $"knowledge_gs_{grade}_{subject}_{pageNumber}_{pageSize}";

        if (_cache != null)
        {
            if (_cache.TryGetValue(cacheKey, out List<Knowledge>? cached))
                return (cached ?? new List<Knowledge>(), 0, 0);
        }

        var query = _dbContext.Knowledges
            .Where(k => k.Grade == grade && k.Subject == subject);

        var totalCount = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        if (_cache != null)
        {
            _cache.Set(cacheKey, items, CacheDuration);
        }

        return (items, totalPages, totalCount);
    }
}
