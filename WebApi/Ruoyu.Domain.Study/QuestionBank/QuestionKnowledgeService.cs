using Qz.Infra.Database.Condition;
using Ruoyu.Infrastructure.Study.Database.Entity.Question;
using Ruoyu.Infrastructure.Study.Database.Tables.Question;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Ruoyu.Domain.Study.QuestionBank;

public class QuestionKnowledgeService(int subject, int grade) : QuestionServiceBase(subject, grade)
{
    /// <summary>
    /// 给题目批量打知识点（幂等：先删后插）
    /// </summary>
    public int TagKnowledge(string questionId, IList<(string knowledgeId, double weight)> tags)
    {
        if (string.IsNullOrWhiteSpace(questionId) || tags == null || tags.Count == 0)
            return 0;

        var db = GetDbEngine();

        // 1. 查出该题已有知识点，避免重复
        var existing = GetByQuestion(questionId)
            .ToDictionary(x => x.KnowledgeId, StringComparer.OrdinalIgnoreCase);

        var toInsert = tags
            .Where(t => !existing.ContainsKey(t.knowledgeId))
            .Select(t => new QuestionKnowledgeEntity
            {
                Id = Guid.NewGuid().ToString(),
                QuestionId = questionId,
                KnowledgeId = t.knowledgeId,
                Weight = t.weight
            })
            .ToList();

        if (toInsert.Count == 0) return 0;
        return db.Executor.Transaction(tran => db.Insert(toInsert, 100, null, tran));
    }

    /// <summary>
    /// 移除题目所有知识点
    /// </summary>
    public bool RemoveAllTags(string questionId)
    {
        var where = new WhereConditions(QuestionKnowledgeTable.QuestionId, questionId);
        return GetDbEngine().Delete(QuestionKnowledgeTable.TableName, where) >= 0;
    }

    /// <summary>
    /// 根据题目取知识点
    /// </summary>
    public List<QuestionKnowledgeEntity> GetByQuestion(string questionId)
    {
        var where = new WhereConditions(QuestionKnowledgeTable.QuestionId, questionId);
        return GetDbEngine().Select<QuestionKnowledgeEntity>(where, null);
    }

    /// <summary>
    /// 根据知识点反查题目 Id
    /// </summary>
    public List<string> GetQuestionsByKnowledge(string knowledgeId)
    {
        var where = new WhereConditions(QuestionKnowledgeTable.KnowledgeId, knowledgeId);
        return GetDbEngine()
               .Select<QuestionKnowledgeEntity>(where, null)
               .Select(e => e.QuestionId)
               .Distinct()
               .ToList();
    }
}