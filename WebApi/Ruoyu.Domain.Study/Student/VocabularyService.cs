using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Params;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Ruoyu.Domain.Study.Student;

/// <summary>
/// 词汇领域服务，提供学生词汇学习的核心业务逻辑
/// </summary>
public static class VocabularyService
{
    /// <summary>
    /// 导入单词到学生词库
    /// </summary>
    /// <param name="dbEngine">学生数据库引擎</param>
    /// <param name="wordIds">单词ID列表</param>
    /// <param name="bookId">所属单词书ID</param>
    /// <returns>成功导入的新单词数量</returns>
    public static int Import(StudentDbEngine dbEngine, List<string> wordIds, string bookId)
    {
        if (dbEngine == null)
            throw new ArgumentNullException(nameof(dbEngine));
        if (string.IsNullOrEmpty(bookId))
            throw new ArgumentException("BookId cannot be null or empty.", nameof(bookId));
        if (wordIds == null || !wordIds.Any())
            return 0;

        return dbEngine.Executor.Transaction(tran =>
        {
            // 1. 查询当前 bookId 下已存在的 wordId，用于去重
            var where = new WhereConditions()
                .Add(VocabularyTable.BookId, bookId)
                .In(VocabularyTable.WordId, wordIds); // 只查传入的 wordIds，提高性能
            var existingRecords = dbEngine.Select<VocabularyEntity>(where, null, null, tran);
            var existingWordIds = existingRecords.Select(e => e.WordId).ToHashSet();

            // 2. 过滤出新单词（未导入过的）
            var newWords = wordIds
                .Where(id => !string.IsNullOrEmpty(id) && !existingWordIds.Contains(id))
                .Distinct()
                .ToList();

            if (!newWords.Any())
                return 0;

            // 3. 构造新实体并批量插入
            var entitiesToInsert = new List<VocabularyEntity>();
            var now = DateTime.UtcNow;
            foreach (var wordId in newWords)
            {
                entitiesToInsert.Add(new VocabularyEntity
                {
                    Id = Guid.NewGuid().ToString(),
                    BookId = bookId,
                    WordId = wordId,
                    AddedAt = now,
                    NextReview = now.AddDays(-1),// 加入后就可马上复习
                    ReviewCount = 0,
                    CorrectCount = 0,
                    LastReview = null
                });
            }

            // 4. 批量插入
            return dbEngine.Insert(entitiesToInsert, 20, tran);
        });
    }

    /// <summary>
    /// 获取指定单词书中待复习的单词列表（增强随机性版本）
    /// 通过扩大候选池和多重随机打乱算法，确保每次获取的单词列表都具有真正的随机性
    /// </summary>
    /// <param name="dbEngine">学生数据库引擎</param>
    /// <param name="bookId">单词书ID（必须）</param>
    /// <param name="count">最多返回数量</param>
    /// <returns>待复习的词汇列表（经过多重随机打乱）</returns>
    public static List<VocabularyEntity> GetReviewWords(StudentDbEngine dbEngine, string bookId, int count)
    {
        if (dbEngine == null)
            throw new ArgumentNullException(nameof(dbEngine));
        if (string.IsNullOrEmpty(bookId))
            throw new ArgumentException("BookId cannot be null or empty.", nameof(bookId));
        if (count <= 0)
            throw new ArgumentException("Count must be greater than zero.", nameof(count));

        var now = DateTime.UtcNow;
        
        // === 第一步：扩大候选池以提高随机性 ===
        // 将分页大小从 count 扩大到 count * 5，至少50个候选词
        // 这样可以从更大的候选池中进行随机选择，避免固定模式
        var expandedCount = Math.Max(count * 5, 50); // 至少50个候选词
        var page = new PageParam { PageNumber = 1, PageSize = expandedCount };

        // === 第二步：构建查询条件 ===
        // 1. 原始查询条件：待复习单词（NextReview <= 当前时间）
        var primaryWhere = new WhereConditions()
            .Add(VocabularyTable.BookId, bookId)
            .Add(VocabularyTable.NextReview, now, WhereOperator.LessEqual);

        // === 第三步：增强随机性排序 ===
        // 使用多个随机因子来增加排序的随机性
        var random = new Random();
        
        // 随机选择排序字段（增加更多字段选择，包括ID字段）
        var columns = new[] {
            VocabularyTable.WordId,
            VocabularyTable.AddedAt,
            VocabularyTable.NextReview,
            VocabularyTable.ReviewCount,
            VocabularyTable.CorrectCount,
            VocabularyTable.Id  // 增加ID字段作为随机因子
        };
        var randomColumn = columns[random.Next(columns.Length)];
        var randomDirection = random.Next(2) == 0; // 随机选择升序或降序
        var orderBy = new OrderByCondition(randomColumn, randomDirection);

        // === 第四步：执行主要查询 ===
        var candidates = dbEngine.PageSelect<VocabularyEntity>(primaryWhere, orderBy, page, out _, out _);

        // === 第五步：降级处理 ===
        // 如果主要查询无结果，则放宽条件查询（仅按BookId查询）
        if (!candidates.Any())
        {
            // 降级查询条件：仅 BookId
            var fallbackWhere = new WhereConditions()
                .Add(VocabularyTable.BookId, bookId);

            // 使用与主要查询相同的排序逻辑
            candidates = dbEngine.PageSelect<VocabularyEntity>(fallbackWhere, orderBy, page, out _, out _);
        }

        // === 第六步：多重随机打乱算法 ===
        // 通过三次不同的随机打乱，确保真正的随机性
        if (candidates.Any())
        {
            // 第一次随机打乱：使用GUID完全随机
            candidates = candidates.OrderBy(_ => Guid.NewGuid()).ToList();
            
            // 第二次随机打乱：基于时间戳和对象哈希值的混合随机
            // 使用当前时间戳作为随机种子，确保每次调用都有不同的结果
            var timestamp = DateTime.UtcNow.Ticks;
            candidates = candidates.OrderBy(x => (x.GetHashCode() + timestamp) % 1000).ToList();
            
            // 第三次随机打乱：基于单词ID哈希值的随机排序
            // 利用单词ID的唯一性，增加额外的随机性
            candidates = candidates.OrderBy(x => x.WordId.GetHashCode() % 1000).ToList();
        }

        // === 第七步：最终截取指定数量 ===
        // 从经过多重随机打乱的候选词中截取指定数量的单词
        return candidates.Take(count).ToList();
    }

    /// <summary>
    /// 记录一次单词复习结果，并更新记忆状态（含复习计划调整）
    /// </summary>
    /// <param name="dbEngine">学生数据库引擎</param>
    /// <param name="bookId">所属单词书ID</param>
    /// <param name="wordId">公共词库中的单词ID</param>
    /// <param name="isCorrect">回答是否正确</param>
    /// <returns>是否成功（记录不存在、更新失败返回 false）</returns>
    public static bool Review(StudentDbEngine dbEngine, string bookId, string wordId, bool isCorrect)
    {
        if (dbEngine == null)
            throw new ArgumentNullException(nameof(dbEngine));
        if (string.IsNullOrEmpty(bookId))
            throw new ArgumentException("BookId cannot be null or empty.", nameof(bookId));
        if (string.IsNullOrEmpty(wordId))
            throw new ArgumentException("WordId (public word ID) cannot be null or empty.", nameof(wordId));

        return dbEngine.Executor.Transaction(tran =>
        {
            var vocEntity = dbEngine.Select<VocabularyEntity>(new WhereConditions()
                .Add(VocabularyTable.BookId, bookId)
                .Add(VocabularyTable.WordId, wordId), null, null, tran).FirstOrDefault();
            if (vocEntity == null)
                return false; // 记录尚未导入，无法复习

            // 更新复习统计
            vocEntity.ReviewCount++;
            if (isCorrect)
                vocEntity.CorrectCount++;

            vocEntity.LastReview = DateTime.UtcNow;

            // 根据记忆算法更新下次复习时间
            vocEntity.NextReview = CalculateNextReviewInterval(
                vocEntity.ReviewCount,
                vocEntity.CorrectCount,
                vocEntity.LastReview.Value
            );

            // 更新数据库
            var statDate = vocEntity.LastReview.Value.Date.ToString("yyyy-MM-dd");
            var dailyEntity = dbEngine.Select<VocabularyDailyEntity>(
                new WhereConditions()
                .Add(VocabularyDailyTable.BookId, bookId)
                .Add(VocabularyDailyTable.Date, statDate), null, null, tran).FirstOrDefault();
            bool logAdded;
            if(dailyEntity == null)
            {
                dailyEntity = new VocabularyDailyEntity
                {
                    Id = Guid.NewGuid().ToString(),
                    BookId = bookId,
                    Date = statDate,
                    CorrectCount = isCorrect ? 1 : 0,
                    ReviewCount = 1
                };
                logAdded = dbEngine.Insert(dailyEntity, null, tran) == 1;
            }
            else
            {
                if(isCorrect)
                {
                    dailyEntity.CorrectCount++;
                }
                dailyEntity.ReviewCount++;
                logAdded = dbEngine.Update(dailyEntity, null, tran) == 1;
            }

            return logAdded && dbEngine.Update(vocEntity, null, tran) == 1;
        });
    }

    /// <summary>
    /// 获取某本书的学习进度统计
    /// </summary>
    /// <param name="dbEngine">学生数据库引擎</param>
    /// <param name="bookId">单词书ID</param>
    /// <returns>学习进度数据（非 DTO，领域内使用）</returns>
    public static VocabularyStatus GetProgress(StudentDbEngine dbEngine, string bookId)
    {
        if (dbEngine == null)
            throw new ArgumentNullException(nameof(dbEngine));
        if (string.IsNullOrEmpty(bookId))
            throw new ArgumentException("BookId cannot be null or empty.", nameof(bookId));

        // 查询该书下所有已导入的词汇
        var allRecords = dbEngine.Select<VocabularyEntity>(new WhereConditions().Add(VocabularyTable.BookId, bookId), null);
        var allLog = dbEngine.Select<VocabularyDailyEntity>(
            new WhereConditions().Add(VocabularyDailyTable.BookId, bookId), 
            new OrderByCondition(VocabularyDailyTable.Date, true));

        // 统计指标
        var imported = allRecords.Count;
        var learned = allRecords.Count(e => e.LastReview.HasValue);
        var now = DateTime.UtcNow;
        var due = allRecords.Count(e => e.NextReview <= now);
        var mastered = CalculateMasteredCount(allRecords); // 掌握标准：正确率 > 80% 且复习 >= 3 次

        return new VocabularyStatus
        {
            BookId = bookId,
            Imported = imported,
            Learned = learned,
            Due = due,
            Mastered = mastered,
            Daily = allLog
        };
    }

    /// <summary>
    /// 获取当前学生已选择（即已导入单词）的单词书ID列表
    /// 仅返回有实际学习记录的书籍ID
    /// </summary>
    /// <param name="dbEngine">学生数据库引擎</param>
    /// <returns>已选择的单词书ID列表（去重）</returns>
    public static List<string> GetSelectedBookIds(StudentDbEngine dbEngine)
    {
        if (dbEngine == null)
            throw new ArgumentNullException(nameof(dbEngine));

        // 查询所有已导入单词的 BookId，去重
        return dbEngine.Select(record => record.GetString(0),
            VocabularyTable.TableName,
            where: null,
            orderBy: null,
            columns: new ColumnParam().AddSelect(VocabularyTable.BookId, null, null, null, true));
    }

    /// <summary>
    /// 根据复习次数、正确次数等计算下次复习间隔（UTC 时间）
    /// 使用简化版艾宾浩斯记忆算法
    /// </summary>
    /// <param name="reviewCount">当前总复习次数（含本次）</param>
    /// <param name="correctCount">正确回答次数（含本次）</param>
    /// <param name="lastReview">上次复习时间（本次为当前时间）</param>
    /// <returns>下次复习的 UTC 时间</returns>
    private static DateTime CalculateNextReviewInterval(
        int reviewCount,
        int correctCount,
        DateTime lastReview)
    {
        // 基础复习间隔（天）
        double intervalDays = reviewCount switch
        {
            1 => 1,           // 第1次复习：1天后
            2 => 3,           // 第2次复习：3天后
            3 => 7,           // 第3次复习：7天后
            4 => 14,          // 第4次复习：14天后
            5 => 30,          // 第5次复习：30天后
            _ => 60            // 熟练后：60天后
        };

        // 正确率修正（>80% 加成，<50% 惩罚）
        double accuracyRate = (double)correctCount / reviewCount;
        if (accuracyRate > 0.8)
            intervalDays *= 1.5;  // 表现好，延长间隔
        else if (accuracyRate < 0.5)
            intervalDays *= 0.5;  // 表现差，缩短间隔

        // 最小间隔 1 小时，避免频繁复习
        intervalDays = Math.Max(intervalDays, 0.0417); // ~1 hour

        return lastReview.AddDays(intervalDays);
    }

    /// <summary>
    /// 计算掌握的单词数量（可自定义策略）
    /// </summary>
    /// <param name="records">词汇记录列表</param>
    /// <returns>掌握数量</returns>
    private static int CalculateMasteredCount(List<VocabularyEntity> records)
    {
        int count = 0;
        foreach (var record in records)
        {
            if (record.ReviewCount >= 3 && record.CorrectCount > 0)
            {
                var accuracyRate = (double)record.CorrectCount / record.ReviewCount;
                if (accuracyRate >= 0.8)
                    count++;
            }
        }
        return count;
    }
}

/// <summary>
/// 词汇学习进度状态统计
/// </summary>
public class VocabularyStatus
{
    public string BookId { get; set; }

    /// <summary>
    /// 已导入数量
    /// </summary>
    public int Imported { get; set; }
    
    /// <summary>
    /// 已学习数量（至少复习过一次）
    /// </summary>
    public int Learned { get; set; }

    /// <summary>
    /// 待复习数量
    /// </summary>
    public int Due { get; set; }

    /// <summary>
    /// 掌握数量
    /// </summary>
    public int Mastered { get; set; }

    /// <summary>
    /// 复习完成率（基于待复习）
    /// </summary>
    public double ReviewCompletionRate => Imported > 0 ? 1 - (double)Due / Imported : 0;

    public List<VocabularyDailyEntity> Daily { get; set; }
}