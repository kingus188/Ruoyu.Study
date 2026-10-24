using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>questions/next 的学习模式。</summary>
public enum VocabQuestionMode
{
    New,
    Review,
    Extra,
}

/// <summary>
/// 每日新词与复习编排、出题与判分（IKKT4V）。状态规则以 ADR-0019 统一语义模型为唯一权威：
/// 新词 = 范围内尚无任何对应卡的单词（一个单词的未学词义同一天一起出，计数按单词）；
/// 今日复习 = 该学生所有到期卡（不限书），其中计划范围内的计入当天打卡要求（首日快照）；
/// 再学一组在打卡完成后继续取新词。范围按书段顺序展开（「持续计划」节）；范围内已无可学新词时
/// 计划保持 Active（只刷新 total_words），当日记“新词已学完”；当日至少有一项任务且全部完成才打卡。
/// 出题只经 IVocabularyQuestionGenerator 端口；正确选项 ID 只落库，不进入任何返回视图。
/// 判分：错/不认识 → Again；对且用时超阈值 → Hard；否则 Good；每题至多评分一次
/// （attempt 与 issued_question 一对一，唯一约束兜底并发重复提交）。
/// </summary>
public sealed class VocabularyLearningService
{
    /// <summary>选词扫描时按单词分批查询已有卡/在途题的批大小。</summary>
    private const int WordChunkSize = 16;

    /// <summary>Due-card page size; the cursor advances through all pages.</summary>
    private const int ReviewScanLimit = 100;

    /// <summary>生成当日快照时读取到期卡的上限。</summary>
    private const int DaySnapshotDueLimit = 500;

    private readonly IStudentProfileRepository _studentRepository;
    private readonly IVocabPlanRepository _planRepository;
    private readonly IVocabPlanDayRepository _planDayRepository;
    private readonly IVocabIssuedQuestionRepository _questionRepository;
    private readonly IVocabAttemptRepository _attemptRepository;
    private readonly IMemoryCardRepository _cardRepository;
    private readonly VocabularyMemoryService _memoryService;
    private readonly VocabularyPlanService _planService;
    private readonly IVocabularyScopeEntryReader _scopeEntryReader;
    private readonly IVocabularyQuestionGenerator _questionGenerator;
    private readonly IUnitOfWork _unitOfWork;
    private readonly VocabularyLearningOptions _options;
    private readonly ILogger<VocabularyLearningService>? _logger;
    private readonly Func<int, int> _pickIndex;

    public VocabularyLearningService(
        IStudentProfileRepository studentRepository,
        IVocabPlanRepository planRepository,
        IVocabPlanDayRepository planDayRepository,
        IVocabIssuedQuestionRepository questionRepository,
        IVocabAttemptRepository attemptRepository,
        IMemoryCardRepository cardRepository,
        VocabularyMemoryService memoryService,
        VocabularyPlanService planService,
        IVocabularyScopeEntryReader scopeEntryReader,
        IVocabularyQuestionGenerator questionGenerator,
        IUnitOfWork unitOfWork,
        IOptions<VocabularyLearningOptions> options,
        ILogger<VocabularyLearningService>? logger = null,
        Func<int, int>? pickIndex = null)
    {
        _studentRepository = studentRepository;
        _planRepository = planRepository;
        _planDayRepository = planDayRepository;
        _questionRepository = questionRepository;
        _attemptRepository = attemptRepository;
        _cardRepository = cardRepository;
        _memoryService = memoryService;
        _planService = planService;
        _scopeEntryReader = scopeEntryReader;
        _questionGenerator = questionGenerator;
        _unitOfWork = unitOfWork;
        _options = options.Value;
        _logger = logger;
        _pickIndex = pickIndex ?? Random.Shared.Next;
    }

    // ===== 今日快照 =====

    /// <summary>
    /// 读取（必要时生成）当日 PlanDay 快照。首次生成需要读词库范围与到期卡
    /// （词库不可用 → 503，不写任何行）；重复调用幂等。
    /// </summary>
    public async Task<VocabTodaySnapshot> GetTodayAsync(Guid studentId, DateOnly localDate, CancellationToken cancellationToken = default)
    {
        var plan = await RequireActivePlanAsync(studentId, cancellationToken).ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow;
        var day = await GetOrCreateDayAsync(plan, localDate, tolerateCatalogFailure: false, cancellationToken).ConfigureAwait(false);
        await TryCompleteDayAsync(day, cancellationToken).ConfigureAwait(false);

        var allDue = await _cardRepository.CountDueAsync(studentId, now, cancellationToken).ConfigureAwait(false);
        var teacherAdjustedAt = await _planService.GetTeacherAdjustedAtAsync(plan.Id, cancellationToken).ConfigureAwait(false);
        return new VocabTodaySnapshot(
            plan.Id,
            localDate,
            day.NewWordsTarget,
            day.NewWordsLearned,
            day.DueInScope.Count,
            day.ReviewedInScope.Count,
            allDue,
            day.CompletedAt,
            day.CompletedAt is not null,
            teacherAdjustedAt,
            day.NewWordsExhausted);
    }

    // ===== 发题 =====

    /// <summary>
    /// 取下一题（mode=new/review/extra），无题可发时返回 done 及原因。
    /// 先复用同种类待答题目（未判分且未过期），再按模式选词/选卡发新题；
    /// 本方法只读 PlanDay（不生成行），词库不可用抛 VocabCatalogUnavailableException
    /// （503，不改任何状态）；PlanDay 由 today/作答路径生成。
    /// </summary>
    public async Task<VocabNextQuestionOutcome> GetNextAsync(
        Guid studentId, VocabQuestionMode mode, DateOnly localDate, CancellationToken cancellationToken = default)
    {
        var plan = await RequireActivePlanAsync(studentId, cancellationToken).ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow;
        var day = await _planDayRepository.FindAsync(plan.Id, localDate, cancellationToken).ConfigureAwait(false);
        var kind = ToKind(mode);

        var pending = await _questionRepository.FindPendingByKindAsync(studentId, kind, false, now, cancellationToken).ConfigureAwait(false);
        if (pending is not null)
        {
            return VocabNextQuestionOutcome.Next(pending);
        }

        if (mode == VocabQuestionMode.Review)
        {
            return await ServeNextReviewAsync(studentId, plan.Id, now, cancellationToken).ConfigureAwait(false);
        }

        if (mode == VocabQuestionMode.Extra && day?.CompletedAt is null)
        {
            throw new VocabDayNotCompletedException();
        }

        if (mode == VocabQuestionMode.New && (day?.NewWordsLearned ?? 0) >= (day?.NewWordsTarget ?? plan.DailyNewWords))
        {
            return VocabNextQuestionOutcome.Done("new-words-completed");
        }

        if (day?.NewWordsExhausted == true)
        {
            // 当日已确认范围内没有可学新词；追加范围会清除该标记。
            return VocabNextQuestionOutcome.Done("scope-exhausted");
        }

        var scope = await ReadScopeAsync(plan, cancellationToken).ConfigureAwait(false);
        var batch = await PickNewWordQuestionsAsync(plan, kind, scope, now, cancellationToken).ConfigureAwait(false);
        if (batch.Count == 0)
        {
            // 范围内全部单词都已有卡（或在途）：计划保持 Active，当日新词视为完成，并刷新 total_words。
            await MarkNewWordsExhaustedAsync(plan, localDate, cancellationToken).ConfigureAwait(false);
            var scopeWordCount = scope.Select(item => item.Entry.NormalizedWord).Distinct(StringComparer.Ordinal).Count();
            await _planService.RefreshTotalWordsAsync(plan.Id, plan.Version, scopeWordCount, cancellationToken).ConfigureAwait(false);
            return VocabNextQuestionOutcome.Done("scope-exhausted");
        }

        await _questionRepository.AddRangeAsync(batch, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return VocabNextQuestionOutcome.Next(batch[0]);
    }

    public async Task<VocabFreeReviewSnapshot> GetFreeReviewsAsync(Guid studentId, DateOnly localDate, CancellationToken cancellationToken = default)
    {
        await RequireNoActivePlanAsync(studentId, cancellationToken).ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow;
        var count = await _cardRepository.CountDueAsync(studentId, now, cancellationToken).ConfigureAwait(false);
        return new VocabFreeReviewSnapshot(studentId, localDate, count);
    }

    public async Task<VocabNextQuestionOutcome> GetNextFreeReviewAsync(Guid studentId, CancellationToken cancellationToken = default)
    {
        await RequireNoActivePlanAsync(studentId, cancellationToken).ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow;
        var pending = await _questionRepository.FindPendingByKindAsync(studentId, VocabQuestionKind.Review, true, now, cancellationToken).ConfigureAwait(false);
        return pending is not null ? VocabNextQuestionOutcome.Next(pending)
            : await ServeNextReviewAsync(studentId, null, now, cancellationToken).ConfigureAwait(false);
    }

    private async Task RequireNoActivePlanAsync(Guid studentId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!await _studentRepository.ExistsAsync(studentId, cancellationToken).ConfigureAwait(false)) throw new VocabStudentNotFoundException();
        cancellationToken.ThrowIfCancellationRequested();
        if (await _planRepository.FindActiveByStudentAsync(studentId, cancellationToken).ConfigureAwait(false) is not null)
            throw new VocabPlanActiveExistsException();
    }

    // ===== 判分 =====

    /// <summary>
    /// 作答判分。同题重复提交返回首次结果不重复评分；过期返回 410；
    /// 评分：错/不认识 → Again，对且实际用时超 SlowAnswerMs → Hard，否则 Good；
    /// 每题至多评分一次由 attempt 唯一约束兜底（并发第二次提交重读首次结果）。
    /// 作答按请求 localDate 归属 PlanDay；词库不可用时仍可判分已发题目。
    /// </summary>
    public async Task<VocabAnswerResult> AnswerAsync(
        Guid questionId,
        Guid studentId,
        Guid? optionId,
        bool unknown,
        int elapsedMs,
        DateOnly localDate,
        CancellationToken cancellationToken = default,
        IReadOnlyList<string>? letters = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var question = await _questionRepository.FindByIdAsync(questionId, cancellationToken).ConfigureAwait(false);
        if (question is null || question.StudentId != studentId)
        {
            throw new VocabQuestionNotFoundException(questionId);
        }

        var now = DateTimeOffset.UtcNow;
        if (question.AnsweredAt is null && now > question.ExpiresAt)
        {
            throw new VocabQuestionExpiredException();
        }

        var fillLetters = question.Direction == VocabQuestionDirection.FillLetters;
        if (fillLetters)
        {
            if (optionId is not null || (unknown && letters is not null) || (!unknown && letters is null))
                throw new VocabLettersInvalidException();
        }
        else if (letters is not null)
        {
            throw new VocabLettersInvalidException();
        }
        else if (unknown)
        {
            if (optionId is not null)
            {
                throw new VocabOptionInvalidException();
            }
        }
        else if (optionId is null)
        {
            throw new VocabOptionInvalidException();
        }

        var isCorrect = !unknown && (fillLetters
            ? JudgeLetters(question, letters!)
            : optionId == question.CorrectOptionId);
        // Validate the new request before replay without changing the saved first answer.
        if (question.AnsweredAt is not null)
        {
            return await LoadFirstResultAsync(question, cancellationToken).ConfigureAwait(false);
        }
        if (!fillLetters && !unknown && question.Options.All(option => option.OptionId != optionId))
        {
            throw new VocabOptionInvalidException();
        }

        var serverElapsedMs = (long)Math.Max(0, (now - question.IssuedAt).TotalMilliseconds);
        var effectiveElapsedMs = (int)Math.Clamp(Math.Max(elapsedMs, serverElapsedMs), 0, int.MaxValue);
        var result = unknown ? VocabAttemptResult.Unknown : isCorrect ? VocabAttemptResult.Correct : VocabAttemptResult.Wrong;
        var slowAnswerMs = fillLetters ? _options.FillLettersSlowAnswerMs : _options.SlowAnswerMs;
        var rating = isCorrect
            ? (effectiveElapsedMs > slowAnswerMs ? ReviewRating.Hard : ReviewRating.Good)
            : ReviewRating.Again;

        var attempt = new VocabAttemptModel
        {
            IssuedQuestionId = question.Id,
            Result = result,
            SelectedOptionId = optionId,
            FilledLetters = fillLetters && !unknown ? letters!.ToList() : null,
            ElapsedMs = effectiveElapsedMs,
            Rating = rating,
            AnsweredAt = now,
            LocalDate = localDate,
        };

        // 第一步：attempt 落库 + 题目标记已判分（唯一约束使并发第二次提交整体失败）。
        await _questionRepository.MarkAnsweredAsync(question.Id, now, cancellationToken).ConfigureAwait(false);
        await _attemptRepository.AddAsync(attempt, cancellationToken).ConfigureAwait(false);
        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (VocabAttemptDuplicateException)
        {
            _unitOfWork.DiscardChanges();
            return await LoadFirstResultAsync(question, cancellationToken).ConfigureAwait(false);
        }

        // 第二步：FSRS 记分（自有事务）+ PlanDay 增量（乐观版本重试）。
        var card = await _memoryService.RecordAsync(
            studentId, question.WordKey, question.MeaningKey, rating, now, question.PlanId, cancellationToken).ConfigureAwait(false);
        await ApplyDayProgressAsync(question, attempt, cancellationToken).ConfigureAwait(false);

        return new VocabAnswerResult(question.Id, result, question.CorrectOptionId, rating, card.DueAt,
            fillLetters ? question.AnswerWord : null);
    }

    private static bool JudgeLetters(VocabIssuedQuestionModel question, IReadOnlyList<string> letters)
    {
        var pattern = question.LetterPattern;
        var answer = question.AnswerWord?.EnumerateRunes().ToArray();
        if (pattern is null || answer is null || pattern.Count != answer.Length
            || letters.Count == 0 || letters.Count != pattern.Count(value => value is null))
            throw new VocabLettersInvalidException();

        var correct = true;
        var index = 0;
        for (var position = 0; position < pattern.Count; position++)
        {
            if (pattern[position] is not null) continue;
            var value = letters[index++];
            if (string.IsNullOrEmpty(value) || !Rune.TryGetRuneAt(value, 0, out var submitted)
                || submitted.Utf16SequenceLength != value.Length || !Rune.IsLetter(submitted))
                throw new VocabLettersInvalidException();
            correct &= Rune.ToUpperInvariant(submitted) == Rune.ToUpperInvariant(answer[position]);
        }
        return correct;
    }

    // ===== 内部：计划与计划日 =====

    private async Task<VocabPlanModel> RequireActivePlanAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var plan = await _planRepository.FindActiveByStudentAsync(studentId, cancellationToken).ConfigureAwait(false)
            ?? throw VocabPlanNotFoundException.NoActivePlan();
        return plan;
    }

    /// <summary>
    /// 读取或生成 PlanDay。首次生成快照 = 当时到期卡 ∩ 计划范围卡键；
    /// tolerateCatalogFailure=true（作答路径）时词库不可用退化为空快照（已发题目仍可判分），
    /// 其余路径词库不可用直接抛出（503，不写任何行）。
    /// </summary>
    private async Task<VocabPlanDayModel> GetOrCreateDayAsync(
        VocabPlanModel plan, DateOnly localDate, bool tolerateCatalogFailure, CancellationToken cancellationToken)
    {
        var existing = await _planDayRepository.FindAsync(plan.Id, localDate, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            return existing;
        }

        var now = DateTimeOffset.UtcNow;
        List<CardKey> dueInScope;
        var newWordsExhausted = false;
        try
        {
            var scope = await ReadScopeAsync(plan, cancellationToken).ConfigureAwait(false);
            var scopeKeys = scope.Select(item => new CardKey(item.Entry.NormalizedWord, item.Entry.MeaningKey)).ToHashSet();
            var dueCards = await _memoryService.GetDueAsync(plan.StudentId, now, limit: DaySnapshotDueLimit, cancellationToken: cancellationToken).ConfigureAwait(false);
            dueInScope = dueCards
                .Where(card => scopeKeys.Contains(new CardKey(card.WordKey, card.MeaningKey)))
                .Select(card => new CardKey(card.WordKey, card.MeaningKey))
                .ToList();
            // 每个范围内词义都已有卡 = 当日没有可学新词（学习页据此提示追加范围）。
            var existingKeys = await _cardRepository.FindExistingKeysAsync(plan.StudentId, scopeKeys, cancellationToken).ConfigureAwait(false);
            newWordsExhausted = existingKeys.Count >= scopeKeys.Count;
        }
        catch (VocabCatalogUnavailableException) when (tolerateCatalogFailure)
        {
            _logger?.LogWarning("Vocabulary catalog unavailable while materializing plan day {LocalDate} for plan {PlanId}; review snapshot is empty.", localDate, plan.Id);
            dueInScope = [];
        }

        var day = new VocabPlanDayModel
        {
            PlanId = plan.Id,
            LocalDate = localDate,
            NewWordsTarget = plan.DailyNewWords,
            NewWordsLearned = 0,
            DueInScope = dueInScope,
            ReviewedInScope = [],
            CompletedAt = null,
            NewWordsExhausted = newWordsExhausted,
            Version = 0,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await _planDayRepository.AddAsync(day, cancellationToken).ConfigureAwait(false);
        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return day;
        }
        catch (VocabPlanDayConflictException)
        {
            // 并发生成同一天：以已存在的行为准。
            _unitOfWork.DiscardChanges();
            var concurrent = await _planDayRepository.FindAsync(plan.Id, localDate, cancellationToken).ConfigureAwait(false);
            return concurrent ?? day;
        }
    }

    /// <summary>完成条件满足时写 completedAt（幂等，只写一次）。</summary>
    private async Task TryCompleteDayAsync(VocabPlanDayModel day, CancellationToken cancellationToken)
    {
        if (day.CompletedAt is not null || !IsDayComplete(day))
        {
            return;
        }

        day.CompletedAt = DateTimeOffset.UtcNow;
        await UpdateDayWithRetryAsync(day, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 当日打卡（「持续计划」节）：至少有一项任务（学过新词或有范围内到期复习）；新词达到当日目标或
    /// 范围内已无可学新词；范围内到期复习全部完成。
    /// </summary>
    private static bool IsDayComplete(VocabPlanDayModel day) =>
        (day.NewWordsLearned >= 1 || day.DueInScope.Count > 0) &&
        (day.NewWordsLearned >= day.NewWordsTarget || day.NewWordsExhausted) &&
        day.ReviewedInScope.Count >= day.DueInScope.Count &&
        day.DueInScope.All(key => day.ReviewedInScope.Contains(key));

    /// <summary>
    /// 记录当日范围内已无可学新词并按新条件判定打卡。PlanDay 不存在时先生成；并发冲突时重读后重放，
    /// 期间计划被修改（范围可能已扩大）则放弃标记，由下一次取题重新判断。
    /// </summary>
    private async Task MarkNewWordsExhaustedAsync(VocabPlanModel plan, DateOnly localDate, CancellationToken cancellationToken)
    {
        for (var attemptIndex = 0; ; attemptIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var day = await GetOrCreateDayAsync(plan, localDate, tolerateCatalogFailure: false, cancellationToken).ConfigureAwait(false);
            var current = await _planRepository.FindByIdAsync(plan.Id, cancellationToken).ConfigureAwait(false);
            if (current is null || current.Version != plan.Version)
            {
                return;
            }

            var changed = !day.NewWordsExhausted;
            day.NewWordsExhausted = true;
            if (day.CompletedAt is null && IsDayComplete(day))
            {
                day.CompletedAt = DateTimeOffset.UtcNow;
                changed = true;
            }
            if (!changed)
            {
                return;
            }

            try
            {
                await _planDayRepository.UpdateAsync(day, cancellationToken).ConfigureAwait(false);
                await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (VocabPlanDayConflictException) when (attemptIndex < 4)
            {
                _unitOfWork.DiscardChanges();
            }
        }
    }

    /// <summary>作答后的 PlanDay 增量：新词计数（按单词）、范围内复习集合、完成判定。</summary>
    private async Task ApplyDayProgressAsync(VocabIssuedQuestionModel question, VocabAttemptModel attempt, CancellationToken cancellationToken)
    {
        if (question.PlanId is not { } planId) return;
        var now = DateTimeOffset.UtcNow;
        for (var attemptIndex = 0; ; attemptIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var day = await _planDayRepository.FindAsync(planId, attempt.LocalDate, cancellationToken).ConfigureAwait(false);
            if (day is null)
            {
                var plan = await _planRepository.FindByIdAsync(planId, cancellationToken).ConfigureAwait(false);
                if (plan is null)
                {
                    return;
                }
                day = await GetOrCreateDayAsync(plan, attempt.LocalDate, tolerateCatalogFailure: true, cancellationToken).ConfigureAwait(false);
            }

            if (question.Kind is VocabQuestionKind.New or VocabQuestionKind.Extra)
            {
                // 单词批次内全部题目已判分（或过期不再阻塞）时按单词计数一次。
                var stillPending = await _questionRepository.HasPendingForWordAsync(
                    question.StudentId, question.WordKey, now, cancellationToken).ConfigureAwait(false);
                if (!stillPending)
                {
                    day.NewWordsLearned += 1;
                }
            }

            if (question.Kind == VocabQuestionKind.Review)
            {
                var key = new CardKey(question.WordKey, question.MeaningKey);
                if (day.DueInScope.Contains(key) && !day.ReviewedInScope.Contains(key))
                {
                    day.ReviewedInScope.Add(key);
                }
            }

            if (IsDayComplete(day) && day.CompletedAt is null)
            {
                day.CompletedAt = DateTimeOffset.UtcNow;
            }

            try
            {
                await UpdateDayWithRetryAsync(day, cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (VocabPlanDayConflictException) when (attemptIndex < 4)
            {
                // 重读后重放增量（计数与集合并集从最新状态重算）。
                _unitOfWork.DiscardChanges();
            }
        }
    }

    private async Task UpdateDayWithRetryAsync(VocabPlanDayModel day, CancellationToken cancellationToken)
    {
        for (var attemptIndex = 0; ; attemptIndex++)
        {
            try
            {
                await _planDayRepository.UpdateAsync(day, cancellationToken).ConfigureAwait(false);
                await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (VocabPlanDayConflictException) when (attemptIndex < 4)
            {
                _unitOfWork.DiscardChanges();
                var fresh = await _planDayRepository.FindAsync(day.PlanId, day.LocalDate, cancellationToken).ConfigureAwait(false);
                if (fresh is null)
                {
                    return;
                }
                // 保留调用方计算的完成时刻语义：只补集合并保留较晚完成时刻。
                fresh.ReviewedInScope = fresh.ReviewedInScope.Union(day.ReviewedInScope).ToList();
                if (day.CompletedAt is not null && fresh.CompletedAt is null && IsDayComplete(fresh))
                {
                    fresh.CompletedAt = day.CompletedAt;
                }
                day = fresh;
            }
        }
    }

    // ===== 内部：选词与发题 =====

    private static VocabQuestionKind ToKind(VocabQuestionMode mode) => mode switch
    {
        VocabQuestionMode.New => VocabQuestionKind.New,
        VocabQuestionMode.Review => VocabQuestionKind.Review,
        VocabQuestionMode.Extra => VocabQuestionKind.Extra,
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    };

    private Task<IReadOnlyList<VocabularyPlanScopeEntry>> ReadScopeAsync(VocabPlanModel plan, CancellationToken cancellationToken) =>
        VocabularyPlanScopeEntry.ReadAsync(_scopeEntryReader, plan.Segments, cancellationToken);

    /// <summary>
    /// 范围内按书段顺序取下一个可学单词（无任何对应卡、无在途新词题），为其全部未学词义发题。
    /// 一个单词的未学词义同一天一起出；计数按单词（作答时结算）。
    /// 返回空列表 = 范围内无可学新词。
    /// </summary>
    private async Task<List<VocabIssuedQuestionModel>> PickNewWordQuestionsAsync(
        VocabPlanModel plan, VocabQuestionKind kind, IReadOnlyList<VocabularyPlanScopeEntry> scope, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var words = scope
            .GroupBy(item => item.Entry.NormalizedWord, StringComparer.Ordinal)
            .Select(group => new { WordKey = group.Key, Meanings = group.ToList() })
            .ToList();

        for (var offset = 0; offset < words.Count; offset += WordChunkSize)
        {
            var chunk = words.Skip(offset).Take(WordChunkSize).ToList();
            var chunkKeys = chunk.SelectMany(word => word.Meanings, (_, item) => new CardKey(item.Entry.NormalizedWord, item.Entry.MeaningKey)).ToList();
            var existingKeys = await _cardRepository.FindExistingKeysAsync(plan.StudentId, chunkKeys, cancellationToken).ConfigureAwait(false);
            var pendingWordKeys = await _questionRepository.FindPendingNewWordKeysAsync(
                plan.StudentId, chunk.Select(word => word.WordKey).ToList(), now, cancellationToken).ConfigureAwait(false);

            foreach (var word in chunk)
            {
                if (pendingWordKeys.Contains(word.WordKey))
                {
                    continue;
                }
                var unlearned = word.Meanings
                    .Where(item => !existingKeys.Contains(new CardKey(item.Entry.NormalizedWord, item.Entry.MeaningKey)))
                    .ToList();
                if (unlearned.Count == 0)
                {
                    // 该单词已有任一对应卡（含跨书同键）→ 不是新词。
                    continue;
                }

                var questions = await CreateQuestionsForMeaningsAsync(
                    plan, kind, unlearned, VocabQuestionDirection.EnglishToChinese, now, cancellationToken).ConfigureAwait(false);
                if (questions.Count > 0)
                {
                    return questions;
                }
                // 全部词义被跳过（词库数据问题）：继续尝试下一个单词，不卡死当天。
            }
        }

        return [];
    }

    /// <summary>为词义列表逐一生成题目；单个词义失败按“带 unitId 重试一次→跳过”处理。
    /// 批内签发时间按词义顺序微秒递增，保证待答队列按同批词义顺序出题。</summary>
    private async Task<List<VocabIssuedQuestionModel>> CreateQuestionsForMeaningsAsync(
        VocabPlanModel plan,
        VocabQuestionKind kind,
        IReadOnlyList<VocabularyPlanScopeEntry> meanings,
        VocabQuestionDirection direction,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var questions = new List<VocabIssuedQuestionModel>();
        for (var index = 0; index < meanings.Count; index++)
        {
            var item = meanings[index];
            var issuedAt = now.AddTicks(10 * (index + 1));
            var unitId = item.UnitScoped ? item.Entry.UnitId : null;
            var question = await CreateQuestionAsync(plan.StudentId, plan.Id, item.BookId, kind, item.Entry, direction, unitId, issuedAt, cancellationToken).ConfigureAwait(false);
            if (question is not null)
            {
                questions.Add(question);
            }
        }

        return questions;
    }

    private async Task<VocabIssuedQuestionModel?> CreateQuestionAsync(
        Guid studentId,
        Guid? planId,
        string bookId,
        VocabQuestionKind kind,
        VocabularyScopeEntry entry,
        VocabQuestionDirection direction,
        string? unitId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var spec = new VocabQuestionSpec(entry.WordId, bookId, entry.MeaningId, unitId, direction);
        var generated = await _questionGenerator.CreateAsync(spec, cancellationToken).ConfigureAwait(false);
        if (generated is null && unitId is not null)
        {
            // 单元 404/422 → 去掉 unitId 用整书重试一次。
            spec = spec with { UnitId = null };
            generated = await _questionGenerator.CreateAsync(spec, cancellationToken).ConfigureAwait(false);
        }

        if (generated is null)
        {
            // 词/词义 404 或重试仍失败：该词义本次跳过并记录原因（不计入打卡要求，不卡死当天）。
            _logger?.LogWarning(
                "Vocabulary question generation skipped for word {WordId} meaning {MeaningId} (kind {Kind}, plan {PlanId}).",
                entry.WordId, entry.MeaningId, kind, planId);
            return null;
        }

        if (direction == VocabQuestionDirection.FillLetters)
        {
            var answer = generated.Options.FirstOrDefault(option => option.IsCorrect)?.Text
                ?? throw new VocabCatalogUnavailableException();
            if (!LetterHiding.IsEligible(answer))
            {
                // Changed catalog content can disagree with the saved card key.
                direction = (VocabQuestionDirection)(_pickIndex(2) + 1);
                if (direction == VocabQuestionDirection.EnglishToChinese)
                    return await CreateQuestionAsync(studentId, planId, bookId, kind, entry, direction, unitId, now, cancellationToken).ConfigureAwait(false);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return BuildIssuedQuestion(studentId, planId, bookId, kind, entry, direction, unitId, generated, now);
    }

    private VocabIssuedQuestionModel BuildIssuedQuestion(
        Guid studentId,
        Guid? planId,
        string bookId,
        VocabQuestionKind kind,
        VocabularyScopeEntry entry,
        VocabQuestionDirection direction,
        string? unitId,
        VocabGeneratedQuestion generated,
        DateTimeOffset now)
    {
        var fillLetters = direction == VocabQuestionDirection.FillLetters;
        // Only choice questions retain options; fill-in-letters keeps the answer and pattern.
        var options = fillLetters ? [] : generated.Options
            .Select(option => new VocabQuestionOption(Guid.NewGuid(), option.Text))
            .ToList();
        var correctIndex = -1;
        for (var index = 0; index < generated.Options.Count; index++)
        {
            if (generated.Options[index].IsCorrect)
            {
                correctIndex = index;
                break;
            }
        }
        if (correctIndex < 0 || (!fillLetters && options.Count < 2))
        {
            throw new VocabCatalogUnavailableException();
        }

        return new VocabIssuedQuestionModel
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            PlanId = planId,
            Kind = kind,
            WordKey = entry.NormalizedWord,
            MeaningKey = entry.MeaningKey,
            WordId = entry.WordId,
            MeaningId = entry.MeaningId,
            BookId = bookId,
            UnitId = unitId,
            Direction = direction,
            Prompt = generated.Prompt,
            Options = options,
            CorrectOptionId = fillLetters ? null : options[correctIndex].OptionId,
            AnswerWord = fillLetters ? generated.Options[correctIndex].Text : null,
            LetterPattern = fillLetters ? LetterHiding.Create(generated.Options[correctIndex].Text, _pickIndex) : null,
            IssuedAt = now,
            ExpiresAt = now.AddMinutes(_options.QuestionExpiryMinutes),
            AnsweredAt = null,
        };
    }

    /// <summary>
    /// 复习发题：按到期时间升序服务该学生全部到期卡（不限书），跳过在途复习题；
    /// The saved target is reused; eligible reviews use three directions.
    /// </summary>
    private async Task<VocabNextQuestionOutcome> ServeNextReviewAsync(
        Guid studentId, Guid? planId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        MemoryCardCursor? cursor = null;
        var sawDue = false;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var dueCards = await _cardRepository.GetDuePageAsync(studentId, now, cursor, ReviewScanLimit, cancellationToken).ConfigureAwait(false);
            if (dueCards.Count == 0) return VocabNextQuestionOutcome.Done(sawDue ? "no-reviewable-due-cards" : "no-due-reviews");
            sawDue = true;
            foreach (var card in dueCards)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var latest = await _questionRepository.FindLatestByCardKeyAsync(studentId, card.WordKey, card.MeaningKey, cancellationToken).ConfigureAwait(false);
                if (latest is null || string.IsNullOrWhiteSpace(latest.BookId)
                    || string.IsNullOrWhiteSpace(latest.WordId) || string.IsNullOrWhiteSpace(latest.MeaningId)) continue;
                var entry = new VocabularyScopeEntry(latest.WordId, card.WordKey, latest.MeaningId, card.MeaningKey, null);
                var typeCount = LetterHiding.IsEligible(card.WordKey) ? 3 : 2;
                var direction = (VocabQuestionDirection)(_pickIndex(typeCount) + 1);
                var question = await CreateQuestionAsync(studentId, planId, latest.BookId, VocabQuestionKind.Review, entry, direction, null, now, cancellationToken).ConfigureAwait(false);
                if (question is null) continue;
                cancellationToken.ThrowIfCancellationRequested();
                await _questionRepository.AddRangeAsync([question], cancellationToken).ConfigureAwait(false);
                await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return VocabNextQuestionOutcome.Next(question);
            }
            var last = dueCards[^1];
            cursor = new MemoryCardCursor(last.DueAt, last.WordKey, last.MeaningKey);
        }
    }

    private async Task<VocabAnswerResult> LoadFirstResultAsync(VocabIssuedQuestionModel question, CancellationToken cancellationToken)
    {
        var first = await _attemptRepository.FindByQuestionIdAsync(question.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new VocabQuestionNotFoundException(question.Id);
        var card = await _cardRepository.FindAsync(question.StudentId, question.WordKey, question.MeaningKey, cancellationToken).ConfigureAwait(false);
        return new VocabAnswerResult(question.Id, first.Result, question.CorrectOptionId, first.Rating, card?.DueAt ?? first.AnsweredAt,
            question.Direction == VocabQuestionDirection.FillLetters ? question.AnswerWord : null);
    }
}
