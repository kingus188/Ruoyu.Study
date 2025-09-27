using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Ruoyu.Study.Library.Infra.Database;
using Ruoyu.Study.Library.Infra.Database.Entity;
using Ruoyu.Study.Library.Infra.Database.Table;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Ruoyu.Study.Library.Domain;

public class QuestionKnowledgeService
{
    public int Subject { get; }
    public int Grade { get; }

    public QuestionKnowledgeService(int subject, int grade)
    {
        Subject = subject;
        Grade = grade;
    }

    /// <summary>
    /// 给题目批量打知识点（仅保留与题目 grade/subject 匹配的知识点）
    /// </summary>
    public int Tag(string questionId, IList<(string knowledgeId, double weight)> tags)
    {
        if (string.IsNullOrWhiteSpace(questionId) || tags == null || tags.Count == 0)
            return 0;

        var db = GetDbEngine();

        /* 1. 题目必须存在 */
        if (!db.Exist(QuestionTable.TableName, new WhereConditions(QuestionTable.Id, questionId))) return 0;

        /* 2. 一次性把将要绑定的知识点全部查出来 */
        var ids = tags.Select(t => t.knowledgeId).Distinct().ToList();
        var tagEntities = KnowledgeService.Get(DbContainer.Get(), ids)
            .ToDictionary(k => k.Id, StringComparer.OrdinalIgnoreCase);

        /* 3. 过滤：知识点必须与题目的 grade/subject 一致 */
        var validTags = tags.Where(t =>
                tagEntities.TryGetValue(t.knowledgeId, out var k) &&
                k.Grade == Grade &&
                k.Subject == Subject)
            .ToList();

        if (validTags.Count == 0) return 0;

        /* 4. 去重：已有绑定关系不再插入 */
        var existing = GetByQuestion(questionId)
            .ToDictionary(x => x.KnowledgeId, StringComparer.OrdinalIgnoreCase);

        var toInsert = validTags
            .Where(t => !existing.ContainsKey(t.knowledgeId))
            .Select(t => new QuestionKnowledge
            {
                Id = Guid.NewGuid().ToString(),
                QuestionId = questionId,
                KnowledgeId = t.knowledgeId,
                Weight = t.weight
            })
            .ToList();

        if (toInsert.Count == 0) return 0;

        /* 5. 事务批量插入 */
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
    public List<QuestionKnowledge> GetByQuestion(string questionId)
    {
        var where = new WhereConditions(QuestionKnowledgeTable.QuestionId, questionId);
        return GetDbEngine().Select<QuestionKnowledge>(where, null);
    }

    /// <summary>
    /// 根据知识点反查题目 Id
    /// </summary>
    public List<string> GetQuestionsByTag(string knowledgeId)
    {
        var where = new WhereConditions(QuestionKnowledgeTable.KnowledgeId, knowledgeId);
        return GetDbEngine()
               .Select<QuestionKnowledge>(where, null)
               .Select(e => e.QuestionId)
               .Distinct()
               .ToList();
    }

    /**********************************************************************/

    private QuestionDbEngine GetDbEngine()
    {
        if (Subject == 0 || Grade == 0)
            throw new InvalidOperationException($"{nameof(Subject)} and {nameof(Grade)} not set");

        var dbEngine = QuestionLibraryDb.GetQuestionDb(Subject, Grade);
        if (dbEngine == null)
            throw new Exception("Create question DB failed.");

        return dbEngine;
    }
}
