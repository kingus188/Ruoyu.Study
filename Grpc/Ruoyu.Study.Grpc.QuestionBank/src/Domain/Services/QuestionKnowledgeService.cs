using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.QuestionBank.Database;
using Ruoyu.Study.QuestionBank.Database.Entity;

namespace Ruoyu.Study.QuestionBank.Domain.Services;

public interface IQuestionKnowledgeService
{
    Task<int> TagAsync(string questionId, IList<(string knowledgeId, double weight)> tags, int subject, int grade);
    Task<bool> RemoveAllTagsAsync(string questionId);
    Task<List<QuestionKnowledge>> GetByQuestionAsync(string questionId);
    Task<List<string>> GetQuestionsByTagAsync(string knowledgeId);
}

public class QuestionKnowledgeService : IQuestionKnowledgeService
{
    private readonly QuestionBankDbContext _dbContext;

    public QuestionKnowledgeService(QuestionBankDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<int> TagAsync(string questionId, IList<(string knowledgeId, double weight)> tags, int subject, int grade)
    {
        if (string.IsNullOrWhiteSpace(questionId) || tags == null || tags.Count == 0)
            return 0;

        // 1. 题目必须存在
        var questionExists = await _dbContext.Questions.AnyAsync(q => q.Id == questionId);
        if (!questionExists) return 0;

        // 2. 一次性把将要绑定的知识点全部查出来
        var ids = tags.Select(t => t.knowledgeId).Distinct().ToList();
        var tagEntities = await _dbContext.Knowledges
            .Where(k => ids.Contains(k.Id))
            .ToListAsync();
        var tagDict = tagEntities.ToDictionary(k => k.Id, StringComparer.OrdinalIgnoreCase);

        // 3. 过滤：知识点必须与题目的 grade/subject 一致
        var validTags = tags.Where(t =>
                tagDict.TryGetValue(t.knowledgeId, out var k) &&
                k.Grade == grade &&
                k.Subject == subject)
            .ToList();

        if (validTags.Count == 0) return 0;

        // 4. 去重：已有绑定关系不再插入
        var existing = await _dbContext.QuestionKnowledges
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

        // 5. 标记知识点为已引用
        foreach (var tag in toInsert)
        {
            if (tagDict.TryGetValue(tag.KnowledgeId, out var knowledge))
            {
                knowledge.IsReferenced = true;
            }
        }

        // 6. 批量插入
        _dbContext.QuestionKnowledges.AddRange(toInsert);
        await _dbContext.SaveChangesAsync();
        return toInsert.Count;
    }

    public async Task<bool> RemoveAllTagsAsync(string questionId)
    {
        var relations = await _dbContext.QuestionKnowledges
            .Where(qk => qk.QuestionId == questionId)
            .ToListAsync();

        if (relations.Count == 0) return true;

        _dbContext.QuestionKnowledges.RemoveRange(relations);
        await _dbContext.SaveChangesAsync();
        return true;
    }

    public async Task<List<QuestionKnowledge>> GetByQuestionAsync(string questionId)
    {
        return await _dbContext.QuestionKnowledges
            .Where(qk => qk.QuestionId == questionId)
            .ToListAsync();
    }

    public async Task<List<string>> GetQuestionsByTagAsync(string knowledgeId)
    {
        return await _dbContext.QuestionKnowledges
            .Where(qk => qk.KnowledgeId == knowledgeId)
            .Select(qk => qk.QuestionId)
            .Distinct()
            .ToListAsync();
    }
}
