using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>
/// 记忆卡存储与 FSRS 调度核心（IKKT4S）。状态规则以 ADR-0019 统一语义模型为准。
/// RecordAsync 在一次保存事务内读取/创建卡、调度并写入卡与日志；
/// 乐观版本冲突自动重试一次，再冲突抛出 MemoryCardConflictException。
/// </summary>
public sealed class VocabularyMemoryService
{
    private readonly IMemoryCardRepository _cardRepository;
    private readonly IMemoryReviewLogRepository _logRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly FsrsScheduler _scheduler;
    private readonly VocabularyFsrsOptions _options;

    public VocabularyMemoryService(
        IMemoryCardRepository cardRepository,
        IMemoryReviewLogRepository logRepository,
        IUnitOfWork unitOfWork,
        IOptions<VocabularyFsrsOptions> options)
    {
        _cardRepository = cardRepository;
        _logRepository = logRepository;
        _unitOfWork = unitOfWork;
        _options = options.Value;
        _scheduler = new FsrsScheduler(_options);
    }

    /// <summary>
    /// 记录一次评分：无卡时创建（FirstLearnedAt=评分时间、FirstLearnedPlanId=本次 planId），
    /// 有卡时在最新状态上调度；卡更新与日志追加在同一保存事务内，失败时两者都不写。
    /// Easy 评分被拒绝（IKKT3Y 技术决定）。
    /// </summary>
    public async Task<MemoryCardModel> RecordAsync(
        Guid studentId,
        string wordKey,
        string meaningKey,
        ReviewRating rating,
        DateTimeOffset reviewedAt,
        Guid? planId = null,
        CancellationToken cancellationToken = default)
    {
        if (rating == ReviewRating.Easy)
        {
            throw new ArgumentOutOfRangeException(nameof(rating), rating, "The Easy rating is not accepted by the vocabulary memory domain.");
        }

        for (var attempt = 0; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existing = await _cardRepository.FindAsync(studentId, wordKey, meaningKey, cancellationToken).ConfigureAwait(false);
            var input = existing ?? new MemoryCardModel
            {
                StudentId = studentId,
                WordKey = wordKey,
                MeaningKey = meaningKey,
                State = MemoryCardState.New,
                DueAt = reviewedAt,
                FirstLearnedAt = reviewedAt,
                FirstLearnedPlanId = planId,
            };

            var (card, log) = _scheduler.Schedule(input, rating, reviewedAt);
            if (existing is null)
            {
                await _cardRepository.AddAsync(card, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await _cardRepository.UpdateAsync(card, cancellationToken).ConfigureAwait(false);
            }

            await _logRepository.AddAsync(log, cancellationToken).ConfigureAwait(false);

            try
            {
                await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return card;
            }
            catch (MemoryCardConflictException) when (attempt == 0)
            {
                // 冲突重试一次：丢弃已跟踪的过期实体，基于最新卡重新调度。
                _unitOfWork.DiscardChanges();
            }
        }
    }

    /// <summary>读取学生的到期卡（due_at &lt;= now），可限定卡键集合，按到期时间升序。</summary>
    public Task<List<MemoryCardModel>> GetDueAsync(
        Guid studentId,
        DateTimeOffset now,
        IReadOnlyCollection<CardKey>? keys = null,
        int limit = 100,
        CancellationToken cancellationToken = default) =>
        _cardRepository.GetDueAsync(studentId, now, keys, limit, cancellationToken);

    /// <summary>
    /// 记忆阶段：无卡为 New；有卡按可配置 stability 阈值分类
    /// （默认 &lt;7 天为 Learning，7–21 天为 Familiar，≥21 天为 Mastered）。
    /// </summary>
    public MemoryStage GetStage(MemoryCardModel? card)
    {
        if (card is null) return MemoryStage.New;
        var stability = card.Stability ?? 0;
        if (stability < _options.FamiliarThresholdDays) return MemoryStage.Learning;
        if (stability < _options.MasteredThresholdDays) return MemoryStage.Familiar;
        return MemoryStage.Mastered;
    }
}
