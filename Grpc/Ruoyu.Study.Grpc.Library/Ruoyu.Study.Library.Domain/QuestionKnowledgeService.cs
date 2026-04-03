using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Library.Infra.Database;
using Ruoyu.Study.Library.Infra.Database.Entity;

namespace Ruoyu.Study.Library.Domain;

public interface IQuestionKnowledgeService
{
    Task<int> TagAsync(string questionId, IList<(string knowledgeId, double weight)> tags, int subject, int grade);
    Task<bool> RemoveAllTagsAsync(string questionId, int subject, int grade);
    Task<List<QuestionKnowledge>> GetByQuestionAsync(string questionId, int subject, int grade);
    Task<List<string>> GetQuestionsByTagAsync(string knowledgeId, int subject, int grade);
}

public class QuestionKnowledgeService : IQuestionKnowledgeService
{
    private readonly IQuestionDbContextFactory _dbContextFactory;
    private readonly IKnowledgeService _knowledgeService;

    public QuestionKnowledgeService(IQuestionDbContextFactory dbContextFactory, IKnowledgeService knowledgeService)
    {
        _dbContextFactory = dbContextFactory;
        _knowledgeService = knowledgeService;
    }

    private QuestionDbContext GetDbContext(int subject, int grade)
    {
        return _dbContextFactory.Create(subject, grade);
    }

    public async Task<int> TagAsync(string questionId, IList<(string knowledgeId, double weight)> tags, int subject, int grade)
    {
        if (string.IsNullOrWhiteSpace(questionId) || tags == null || tags.Count == 0)
            return 0;

        using var dbContext = GetDbContext(subject, grade);

        // 1. 题目必须存在
        var questionExists = await dbContext.Questions.AnyAsync(q => q.Id == questionId);
        if (!questionExists) return 0;

        // 2. 一次性把将要绑定的知识点全部查出来
        var ids = tags.Select(t => t.knowledgeId).Distinct().ToList();
        var tagEntities = await _knowledgeService.GetAsync(ids);
        var tagDict = tagEntities.ToDictionary(k => k.Id, StringComparer.OrdinalIgnoreCase);

        // 3. 过滤：知识点必须与题目的 grade/subject 一致
        var validTags = tags.Where(t =>
                tagDict.TryGetValue(t.knowledgeId, out var k) &&
                k.Grade == grade &&
                k.Subject == subject)
            .ToList();

        if (validTags.Count == 0) return 0;

        // 4. 去重：已有绑定关系不再插入
        var existing = await dbContext.QuestionKnowledges
            .Where(qk => qk.QuestionId == questionId)
            .Select(qk => qk.KnowledgeId)
            .ToListAsync();

        var existingSet = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);

        var toInsert = validTags
            .Where(t => !existingSet.Contains(t.knowledgeId))
            .Select(t => new QuestionKnowledge
            {
                Id = Guid.NewGuid().ToString(),
                QuestionId = questionId,
                KnowledgeId = t.knowledgeId,
                Weight = t.weight
            })
            .ToList();

        if (toInsert.Count == 0) return 0;

        // 5. 批量插入
        dbContext.QuestionKnowledges.AddRange(toInsert);
        return await dbContext.SaveChangesAsync();
    }

    public async Task<bool> RemoveAllTagsAsync(string questionId, int subject, int grade)
    {
        using var dbContext = GetDbContext(subject, grade);

        var relations = await dbContext.QuestionKnowledges
            .Where(qk => qk.QuestionId == questionId)
            .ToListAsync();

        if (relations.Count == 0) return true;

        dbContext.QuestionKnowledges.RemoveRange(relations);
        await dbContext.SaveChangesAsync();
        return true;
    }

    public async Task<List<QuestionKnowledge>> GetByQuestionAsync(string questionId, int subject, int grade)
    {
        using var dbContext = GetDbContext(subject, grade);
        return await dbContext.QuestionKnowledges
            .Where(qk => qk.QuestionId == questionId)
            .ToListAsync();
    }

    public async Task<List<string>> GetQuestionsByTagAsync(string knowledgeId, int subject, int grade)
    {
        using var dbContext = GetDbContext(subject, grade);
        return await dbContext.QuestionKnowledges
            .Where(qk => qk.KnowledgeId == knowledgeId)
            .Select(qk => qk.QuestionId)
            .Distinct()
            .ToListAsync();
    }
}
