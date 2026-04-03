using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Library.Infra.Database;
using Ruoyu.Study.Library.Infra.Database.Entity;

namespace Ruoyu.Study.Library.Domain;

public interface IQuestionService
{
    Task<Question?> AddAsync(string userId, Question entity, int subject, int grade);
    Task<Question?> GetAsync(string id, int subject, int grade);
    Task<(List<Question> items, int totalPages, int totalCount)> SearchAsync(string? keyword, int? level, int? type, int subject, int grade, int page, int size);
    Task<List<Question>> GetByIdsAsync(List<string> ids, int subject, int grade);
}

public class QuestionService : IQuestionService
{
    private readonly IQuestionDbContextFactory _dbContextFactory;

    public QuestionService(IQuestionDbContextFactory dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    private QuestionDbContext GetDbContext(int subject, int grade)
    {
        return _dbContextFactory.Create(subject, grade);
    }

    public async Task<Question?> AddAsync(string userId, Question entity, int subject, int grade)
    {
        if (entity == null || (entity.Picture == null && string.IsNullOrEmpty(entity.Content)))
        {
            throw new ArgumentNullException(nameof(entity));
        }

        using var dbContext = GetDbContext(subject, grade);

        entity.Id = Guid.NewGuid().ToString();
        entity.CreatedAt = DateTime.UtcNow;
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UserId = userId;
        entity.Subject = subject;
        entity.Grade = grade;

        dbContext.Questions.Add(entity);
        await dbContext.SaveChangesAsync();
        return entity;
    }

    public async Task<Question?> GetAsync(string id, int subject, int grade)
    {
        using var dbContext = GetDbContext(subject, grade);
        return await dbContext.Questions.FindAsync(id);
    }

    public async Task<(List<Question> items, int totalPages, int totalCount)> SearchAsync(
        string? keyword, int? level, int? type,
        int subject, int grade, int page, int size)
    {
        using var dbContext = GetDbContext(subject, grade);

        var query = dbContext.Questions.AsQueryable();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            query = query.Where(q => q.Content != null && EF.Functions.Like(q.Content, $"%{keyword}%"));
        }

        if (level.HasValue && level.Value > 0)
        {
            query = query.Where(q => q.Level == level.Value);
        }

        if (type.HasValue && type.Value > 0)
        {
            query = query.Where(q => q.Type == type.Value);
        }

        query = query.Where(q => q.Subject == subject && q.Grade == grade);

        var totalCount = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)size);

        var items = await query
            .OrderByDescending(q => q.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync();

        return (items, totalPages, totalCount);
    }

    public async Task<List<Question>> GetByIdsAsync(List<string> ids, int subject, int grade)
    {
        using var dbContext = GetDbContext(subject, grade);
        return await dbContext.Questions
            .Where(q => ids.Contains(q.Id))
            .OrderByDescending(q => q.CreatedAt)
            .ToListAsync();
    }
}
