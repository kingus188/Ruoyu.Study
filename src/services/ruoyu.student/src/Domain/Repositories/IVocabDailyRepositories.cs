using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IVocabPlanDayRepository
{
    Task<VocabPlanDayModel?> FindAsync(Guid planId, DateOnly localDate, CancellationToken cancellationToken = default);

    Task AddAsync(VocabPlanDayModel day, CancellationToken cancellationToken = default);

    Task<VocabPlanDayModel?> FindExtraBatchDayAsync(Guid planId, Guid? batchOrQuestionId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 按乐观版本约定更新（实体版本 = 读到的版本 + 1，OriginalValue 固定为读到的版本）；
    /// 并发写由保存时的 VocabPlanDayConflictException 暴露，调用方重读后重放增量。
    /// </summary>
    Task UpdateAsync(VocabPlanDayModel day, CancellationToken cancellationToken = default);

    /// <summary>
    /// 计划范围变化后清除该计划所有计划日（含已打卡的日）的“新词已学完”标记，不改 completed_at
    /// （随调用方的下一次保存生效，并递增版本，让并发中的旧标记写入以版本冲突重放）。
    /// </summary>
    Task ClearNewWordsExhaustedAsync(Guid planId, CancellationToken cancellationToken = default);
}

public interface IVocabIssuedQuestionRepository
{
    Task<VocabIssuedQuestionModel?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Serializes settlement of a student's new-word meanings within the current transaction.</summary>
    Task LockNewWordAnswersAsync(Guid studentId, string wordKey, CancellationToken cancellationToken = default);

    /// <summary>在已跟踪实体上标记判分时刻（与 attempt 同一保存事务）。</summary>
    Task MarkAnsweredAsync(Guid id, DateTimeOffset answeredAt, CancellationToken cancellationToken = default);

    /// <summary>Next pending question of the requested kind, ordered by issuance. Free and plan-associated queues remain separate.</summary>
    Task<VocabIssuedQuestionModel?> FindPendingByKindAsync(Guid studentId, VocabQuestionKind kind, bool freeReview, DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>Pending new/extra word keys, optionally excluding the plan whose queue can be resumed.</summary>
    Task<HashSet<string>> FindPendingNewWordKeysAsync(Guid studentId, IReadOnlyCollection<string> wordKeys, DateTimeOffset now, Guid? exceptPlanId = null, CancellationToken cancellationToken = default);

    /// <summary>待答复习题的卡键集合（复习发题时跳过在途卡）。</summary>
    Task<HashSet<CardKey>> FindPendingReviewCardKeysAsync(Guid studentId, DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>该卡键最近一次已发题目（复用其 wordId/meaningId/bookId 定位词库出题目标）。</summary>
    Task<VocabIssuedQuestionModel?> FindLatestByCardKeyAsync(Guid studentId, string wordKey, string meaningKey, CancellationToken cancellationToken = default);

    /// <summary>该单词是否仍有待答（未判分且未过期）的新词/再学一组题目。</summary>
    Task<bool> HasPendingForWordAsync(Guid studentId, string wordKey, DateTimeOffset now, CancellationToken cancellationToken = default);

    Task<VocabIssuedQuestionModel?> FindPendingDailyAsync(Guid planId, VocabQuestionKind kind,
        IReadOnlyCollection<CardKey> keys, DateTimeOffset now, CancellationToken cancellationToken = default);

    Task AddRangeAsync(IReadOnlyCollection<VocabIssuedQuestionModel> questions, CancellationToken cancellationToken = default);
}

public interface IVocabAttemptRepository
{
    Task<VocabAttemptModel?> FindByQuestionIdAsync(Guid questionId, CancellationToken cancellationToken = default);

    Task AddAsync(VocabAttemptModel attempt, CancellationToken cancellationToken = default);
}
