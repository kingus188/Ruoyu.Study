using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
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
    Task<(bool success, bool isReferenced, bool wouldCreateCycle)> UpdateAsync(Knowledge entity, string userId);
    Task<Knowledge?> GetAsync(string id);
    Task<List<Knowledge>> GetAsync(List<string> ids);
    Task<bool> ExistAsync(string name, int subject, int grade);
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
    private static int _cacheVersion = 0;

    public KnowledgeService(QuestionBankDbContext dbContext, IMemoryCache? cache = null)
    {
        _dbContext = dbContext;
        _cache = cache;
    }

    private static void InvalidateCache() => Interlocked.Increment(ref _cacheVersion);

    public async Task<(bool success, bool isDuplicate)> AddAsync(Knowledge entity, string userId)
    {
        var isDuplicate = await ExistAsync(entity.Name, entity.Subject ?? 0, entity.Grade ?? 0);
        if (isDuplicate)
        {
            return (false, true);
        }

        entity.Id = Guid.NewGuid().ToString();
        entity.CreatedBy = userId;
        entity.CreatedAt = DateTime.UtcNow;

        _dbContext.Knowledges.Add(entity);
        await _dbContext.SaveChangesAsync();
        InvalidateCache();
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
        InvalidateCache();
        return (true, false);
    }

    public async Task<(bool success, bool isReferenced, bool wouldCreateCycle)> UpdateAsync(Knowledge entity, string userId)
    {
        var existedEntity = await GetAsync(entity.Id);
        if (existedEntity == null)
        {
            return (false, false, false);
        }

        if (existedEntity.IsReferenced)
        {
            return (false, true, false);
        }

        // 检查循环引用：若要更新 ParentId，检测是否会导致循环
        if (entity.ParentId != existedEntity.ParentId && !string.IsNullOrEmpty(entity.ParentId))
        {
            if (entity.ParentId == entity.Id)
            {
                return (false, false, true); // 自己不能作为自己的父级
            }

            // 递归向上查找祖先节点，判断是否包含当前节点
            if (await WouldCreateCycleAsync(entity.Id, entity.ParentId))
            {
                return (false, false, true);
            }

            existedEntity.ParentId = entity.ParentId;
        }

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
        InvalidateCache();
        return (true, false, false);
    }

    /// <summary>
    /// 检测将 childId 的父级设置为 parentId 是否会创建循环引用。
    /// 通过递归向上遍历祖先链，判断是否包含 childId 自身。
    /// </summary>
    private async Task<bool> WouldCreateCycleAsync(string childId, string parentId)
    {
        var current = parentId;
        var visited = new HashSet<string>();

        while (!string.IsNullOrEmpty(current))
        {
            if (current == childId)
                return true; // 发现循环

            if (!visited.Add(current))
                return true; // 已访问过，防止异常数据

            var node = await _dbContext.Knowledges
                .AsNoTracking()
                .Where(k => k.Id == current)
                .Select(k => new { k.Id, k.ParentId })
                .FirstOrDefaultAsync();

            if (node == null)
                return false; // 父级不存在，安全

            current = node.ParentId;
        }

        return false;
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

    public async Task<bool> ExistAsync(string name, int subject, int grade)
    {
        return await _dbContext.Knowledges.AnyAsync(k => k.Name == name && k.Subject == subject && k.Grade == grade);
    }

    public async Task<List<Knowledge>> GetLikeAsync(string name)
    {
        return await _dbContext.Knowledges
            .Where(k => EF.Functions.ILike(k.Name, $"%{name}%"))
            .ToListAsync();
    }

    public async Task<List<Knowledge>> GetChildrenAsync(string? parentId)
    {
        var cacheKey = $"knowledge_v{_cacheVersion}_children_{parentId ?? "root"}";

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
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 10;

        var cacheKey = $"knowledge_v{_cacheVersion}_all_{pageNumber}_{pageSize}";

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
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 10;

        var cacheKey = $"knowledge_v{_cacheVersion}_gs_{grade}_{subject}_{pageNumber}_{pageSize}";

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
