using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Params;
using Ruoyu.Study.Student.Infra.Database;
using Ruoyu.Study.Student.Infra.Database.Entity;
using Ruoyu.Study.Student.Infra.Database.Table;

namespace Ruoyu.Study.Student.Domain;

/// <summary>
/// 词汇学习领域服务
/// </summary>
public static class VocabularyLearningService
{
    /// <summary>
    /// 导入单词到学生个人词库
    /// </summary>
    public static (int imported, int skipped) ImportVocabulary(
        StudentDbEngine dbEngine, string studentId, string bookId, List<string> wordIds)
    {
        if (string.IsNullOrEmpty(bookId) || wordIds == null || !wordIds.Any())
            return (0, 0);

        return dbEngine.Executor.Transaction(tran =>
        {
            // 查询已存在的单词
            var where = new WhereConditions()
                .Add(StudentVocabularyTable.StudentId, studentId)
                .Add(StudentVocabularyTable.BookId, bookId)
                .In(StudentVocabularyTable.WordId, wordIds);

            var existing = dbEngine.Select<StudentVocabularyEntity>(where, null, null, tran);
            var existingWordIds = existing.Select(e => e.WordId).ToHashSet();

            // 过滤出新单词
            var newWords = wordIds
                .Where(id => !string.IsNullOrEmpty(id) && !existingWordIds.Contains(id))
                .Distinct()
                .ToList();

            if (!newWords.Any())
                return (0, wordIds.Count);

            // 批量插入
            var now = DateTime.UtcNow;
            var entities = newWords.Select(wordId => new StudentVocabularyEntity
            {
                Id = Guid.NewGuid().ToString(),
                StudentId = studentId,
                BookId = bookId,
                WordId = wordId,
                AddedAt = now,
                NextReview = now, // 加入后可马上复习
                ReviewCount = 0,
                CorrectCount = 0,
                MasteryLevel = MasteryLevel.NotMastered
            }).ToList();

            var inserted = dbEngine.Insert(entities, 50, tran);
            return (inserted, wordIds.Count - inserted);
        });
    }

    /// <summary>
    /// 获取待复习的单词列表
    /// </summary>
    public static List<StudentVocabularyEntity> GetReviewWords(
        StudentDbEngine dbEngine, string studentId, string bookId, int count)
    {
        var now = DateTime.UtcNow;
        var where = new WhereConditions()
            .Add(StudentVocabularyTable.StudentId, studentId)
            .Add(StudentVocabularyTable.BookId, bookId)
            .Add(StudentVocabularyTable.NextReview, now, WhereOperator.LessEqual);

        var page = new PageParam { PageNumber = 1, PageSize = count };
        var orderBy = new OrderByCondition(StudentVocabularyTable.NextReview);

        return dbEngine.PageSelect<StudentVocabularyEntity>(where, orderBy, page, out _, out _);
    }

    /// <summary>
    /// 记录单词复习结果
    /// </summary>
    public static bool RecordReview(StudentDbEngine dbEngine, string studentId, 
        string bookId, string wordId, bool isCorrect)
    {
        return dbEngine.Executor.Transaction(tran =>
        {
            var where = new WhereConditions()
                .Add(StudentVocabularyTable.StudentId, studentId)
                .Add(StudentVocabularyTable.BookId, bookId)
                .Add(StudentVocabularyTable.WordId, wordId);

            var entity = dbEngine.Select<StudentVocabularyEntity>(where, null, null, tran).FirstOrDefault();
            if (entity == null) return false;

            // 更新复习统计
            entity.ReviewCount++;
            if (isCorrect) entity.CorrectCount++;
            entity.LastReview = DateTime.UtcNow;

            // 计算下次复习时间
            entity.NextReview = CalculateNextReview(entity.ReviewCount, entity.CorrectCount, entity.LastReview.Value);

            // 更新掌握程度
            entity.MasteryLevel = CalculateMasteryLevel(entity.ReviewCount, entity.CorrectCount);

            // 记录每日统计
            RecordDailyStat(dbEngine, studentId, bookId, isCorrect, tran);

            return dbEngine.Update(entity, null, tran) > 0;
        });
    }

    /// <summary>
    /// 获取学习进度
    /// </summary>
    public static LearningProgress GetLearningProgress(StudentDbEngine dbEngine, string studentId, string bookId)
    {
        var where = new WhereConditions()
            .Add(StudentVocabularyTable.StudentId, studentId)
            .Add(StudentVocabularyTable.BookId, bookId);

        var allRecords = dbEngine.Select<StudentVocabularyEntity>(where);
        var now = DateTime.UtcNow;

        return new LearningProgress
        {
            BookId = bookId,
            Imported = allRecords.Count,
            Learned = allRecords.Count(e => e.LastReview.HasValue),
            Due = allRecords.Count(e => e.NextReview <= now),
            Mastered = allRecords.Count(e => e.MasteryLevel == MasteryLevel.Mastered),
            CompletionRate = allRecords.Any() ? 
                (double)allRecords.Count(e => e.MasteryLevel == MasteryLevel.Mastered) / allRecords.Count : 0
        };
    }

    /// <summary>
    /// 更新掌握程度
    /// </summary>
    public static bool UpdateMasteryLevel(StudentDbEngine dbEngine, string studentId,
        string bookId, string wordId, MasteryLevel level)
    {
        var where = new WhereConditions()
            .Add(StudentVocabularyTable.StudentId, studentId)
            .Add(StudentVocabularyTable.BookId, bookId)
            .Add(StudentVocabularyTable.WordId, wordId);

        var entity = dbEngine.Select<StudentVocabularyEntity>(where).FirstOrDefault();
        if (entity == null) return false;

        entity.MasteryLevel = level;
        return dbEngine.Update(entity) > 0;
    }

    /// <summary>
    /// 获取学生已选择的单词书列表
    /// </summary>
    public static List<string> GetSelectedBookIds(StudentDbEngine dbEngine, string studentId)
    {
        return dbEngine.Select(record => record.GetString(0),
            StudentVocabularyTable.TableName,
            new WhereConditions().Add(StudentVocabularyTable.StudentId, studentId),
            null,
            new ColumnParam().AddSelect(StudentVocabularyTable.BookId, null, null, null, true));
    }

    #region Private Methods

    private static void RecordDailyStat(StudentDbEngine dbEngine, string studentId, 
        string bookId, bool isCorrect, IDbTransaction tran)
    {
        var statDate = DateTime.UtcNow.Date.ToString("yyyy-MM-dd");
        var where = new WhereConditions()
            .Add(VocabularyDailyStatTable.StudentId, studentId)
            .Add(VocabularyDailyStatTable.BookId, bookId)
            .Add(VocabularyDailyStatTable.Date, statDate);

        var stat = dbEngine.Select<VocabularyDailyStatEntity>(where, null, null, tran).FirstOrDefault();

        if (stat == null)
        {
            stat = new VocabularyDailyStatEntity
            {
                Id = Guid.NewGuid().ToString(),
                StudentId = studentId,
                BookId = bookId,
                Date = statDate,
                ReviewCount = 1,
                CorrectCount = isCorrect ? 1 : 0
            };
            dbEngine.Insert(stat, null, tran);
        }
        else
        {
            stat.ReviewCount++;
            if (isCorrect) stat.CorrectCount++;
            dbEngine.Update(stat, null, tran);
        }
    }

    private static DateTime CalculateNextReview(int reviewCount, int correctCount, DateTime lastReview)
    {
        // 艾宾浩斯遗忘曲线简化版
        double intervalDays = reviewCount switch
        {
            1 => 1,
            2 => 3,
            3 => 7,
            4 => 14,
            5 => 30,
            _ => 60
        };

        // 正确率修正
        double accuracy = reviewCount > 0 ? (double)correctCount / reviewCount : 0;
        if (accuracy > 0.8)
            intervalDays *= 1.5;
        else if (accuracy < 0.5)
            intervalDays *= 0.5;

        return lastReview.AddDays(Math.Max(intervalDays, 0.04)); // 最小1小时
    }

    private static MasteryLevel CalculateMasteryLevel(int reviewCount, int correctCount)
    {
        if (reviewCount >= 5 && correctCount > 0)
        {
            var accuracy = (double)correctCount / reviewCount;
            if (accuracy >= 0.8)
                return MasteryLevel.Mastered;
        }

        if (reviewCount >= 2)
            return MasteryLevel.InReview;

        return MasteryLevel.NotMastered;
    }

    #endregion
}

public class LearningProgress
{
    public string BookId { get; set; } = string.Empty;
    public int Imported { get; set; }
    public int Learned { get; set; }
    public int Due { get; set; }
    public int Mastered { get; set; }
    public double CompletionRate { get; set; }
}

public enum MasteryLevel
{
    NotMastered = 0,
    InReview = 1,
    Mastered = 2
}
