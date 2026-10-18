using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKKT4V 每日学习编排与判分的领域行为测试（InMemory，伪造范围词条与出题端口）。
/// 状态规则以 ADR-0019 统一语义模型为准：新词按单词计数（多词义同天一起出）、
/// 打卡只算当日新词 + 范围内到期复习（首日快照）、再学一组在打卡完成后继续、
/// 每题至多评分一次、completedAt 不撤销。HTTP 层泄漏断言见 VocabularyLearningHttpEndpointTests；
/// 数据库级联/并发/迁移形态见 VocabularyDailyPostgresTests / VocabularyDailyMigrationPostgresTests。
/// </summary>
public sealed class VocabularyLearningServiceTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 10, 11);

    private readonly StudentDbContext _dbContext;
    private readonly StubScopeEntryReader _scopeReader;
    private readonly StubQuestionGenerator _generator;
    private readonly PlanScopeCountReader _planScopeCountReader;
    private readonly VocabularyPlanService _planService;
    private readonly VocabularyLearningService _service;
    private readonly VocabularyMemoryService _memoryService;
    private readonly VocabIssuedQuestionRepository _questionRepo;

    public VocabularyLearningServiceTests()
    {
        var options = new DbContextOptionsBuilder<StudentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _dbContext = new StudentDbContext(options);
        _dbContext.Database.EnsureCreated();
        _scopeReader = new StubScopeEntryReader();
        _generator = new StubQuestionGenerator();
        _memoryService = CreateMemoryService();
        _planScopeCountReader = new PlanScopeCountReader(_scopeReader);
        _planService = new VocabularyPlanService(
            new VocabPlanRepository(_dbContext),
            new VocabPlanChangeRepository(_dbContext),
            _planScopeCountReader,
            new UnitOfWork(_dbContext));
        _questionRepo = new VocabIssuedQuestionRepository(_dbContext);
        _service = CreateService();
    }

    public void Dispose() => _dbContext.Dispose();

    private VocabularyMemoryService CreateMemoryService() => new(
        new MemoryCardRepository(_dbContext),
        new MemoryReviewLogRepository(_dbContext),
        new UnitOfWork(_dbContext),
        Options.Create(new VocabularyFsrsOptions()));

    private VocabularyLearningService CreateService(VocabularyLearningOptions? options = null, Func<int, int>? pickIndex = null) => new(
        new StudentProfileRepository(_dbContext),
        new VocabPlanRepository(_dbContext),
        new VocabPlanDayRepository(_dbContext),
        _questionRepo,
        new VocabAttemptRepository(_dbContext),
        new MemoryCardRepository(_dbContext),
        _memoryService,
        _planService,
        _scopeReader,
        _generator,
        new UnitOfWork(_dbContext),
        Options.Create(options ?? new VocabularyLearningOptions()),
        pickIndex: pickIndex ?? (_ => 0));

    private async Task<VocabPlanModel> CreatePlanAsync(int dailyNewWords)
    {
        var student = Guid.NewGuid();
        return await _planService.CreateAsync(student, VocabPlanActor.AsStudent(), "book-1", null, dailyNewWords);
    }

    private static VocabularyScopeEntry Entry(string word, string meaning, string? unitId = null) =>
        new($"wid-{word}-{meaning}", word, $"mid-{word}-{meaning}", $"mk-{word}-{meaning}", unitId);

    /// <summary>建计划并配置 n 个单词（各一词义）的范围。</summary>
    private async Task<VocabPlanModel> CreatePlanWithWordsAsync(int wordCount, int dailyNewWords)
    {
        _scopeReader.Entries = Enumerable.Range(1, wordCount)
            .Select(index => Entry($"w{index}", "m1"))
            .ToList();
        return await CreatePlanAsync(dailyNewWords);
    }

    private Task<VocabAnswerResult> AnswerCorrectAsync(VocabIssuedQuestionModel question, DateOnly? localDate = null, int elapsedMs = 100) =>
        _service.AnswerAsync(question.Id, question.StudentId, question.CorrectOptionId, unknown: false, elapsedMs, localDate ?? Day);

    private Task<VocabAnswerResult> AnswerWrongAsync(VocabIssuedQuestionModel question, DateOnly? localDate = null, int elapsedMs = 100) =>
        _service.AnswerAsync(question.Id, question.StudentId, question.Options.First(option => option.OptionId != question.CorrectOptionId).OptionId, unknown: false, elapsedMs, localDate ?? Day);

    private async Task<VocabIssuedQuestionModel> LearnOneNewWordAsync(VocabPlanModel plan)
    {
        var outcome = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day);
        Assert.NotNull(outcome.Question);
        return outcome.Question!;
    }

    [Fact]
    public async Task DefaultConfigurationKeepsNewAndExtraQuestionsEnglishToChinese()
    {
        _scopeReader.Entries = [Entry("explode", "burst"), Entry("look after", "care")];
        var plan = await CreatePlanAsync(1);
        var service = CreateService(new VocabularyLearningOptions(),
            _ => throw new InvalidOperationException("New and extra words must not draw a review type."));
        var first = (await service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day)).Question!;
        Assert.Equal(VocabQuestionDirection.EnglishToChinese, first.Direction);
        await service.AnswerAsync(first.Id, plan.StudentId, first.CorrectOptionId, false, 100, Day);
        var extra = (await service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day)).Question!;
        Assert.Equal(VocabQuestionDirection.EnglishToChinese, extra.Direction);
        Assert.All(_generator.Requests, request => Assert.False(request.ChineseToEnglish));
    }

    // ===== 场景：学完当日新词 → 无范围内复习时当天完成 =====

    [Fact]
    public async Task LearningDailyNewWordsCompletesDayWhenNoInScopeReviews()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 25, dailyNewWords: 20);

        for (var learned = 0; learned < 20; learned++)
        {
            var question = await LearnOneNewWordAsync(plan);
            await AnswerCorrectAsync(question);
        }

        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(20, today.NewWordsLearned);
        Assert.Equal(0, today.ReviewRequired);
        Assert.True(today.CompletedAt is not null);
        Assert.True(today.CanLearnExtra);

        var done = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day);
        Assert.Null(done.Question);
        Assert.Equal("new-words-completed", done.DoneReason);
    }

    [Fact]
    public async Task InScopeDueReviewMustBeCompletedBeforeDayCompletes()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 22, dailyNewWords: 20);
        // 范围内 w21 的卡已到期（2 分钟前评 Again → 1 分钟后到期，已过期即到期）。
        await _memoryService.RecordAsync(plan.StudentId, "w21", "mk-w21-m1", ReviewRating.Again, DateTimeOffset.UtcNow.AddMinutes(-2), plan.Id);

        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(1, today.ReviewRequired);
        Assert.False(today.CompletedAt is not null);

        for (var learned = 0; learned < 20; learned++)
        {
            var question = await LearnOneNewWordAsync(plan);
            await AnswerCorrectAsync(question);
        }

        today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(20, today.NewWordsLearned);
        Assert.False(today.CompletedAt is not null);

        // w21 有已发题目历史（首次评分即由判分路径落题）：这里直接补一行历史以复用定位。
        await SeedQuestionHistoryAsync(plan, "w21", "mk-w21-m1", "wid-w21-m1", "mid-w21-m1");
        var review = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, Day);
        Assert.NotNull(review.Question);
        Assert.Equal(VocabQuestionKind.Review, review.Question!.Kind);
        Assert.Equal(("w21", "mk-w21-m1"), (review.Question.WordKey, review.Question.MeaningKey));

        await AnswerCorrectAsync(review.Question!);
        today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(1, today.ReviewCompleted);
        Assert.True(today.CompletedAt is not null);
    }

    [Fact]
    public async Task OutOfScopeDueCardCountsInAllDueButNotInCheckIn()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 5, dailyNewWords: 2);
        // 范围外（zzz 书）的到期卡：计入全部到期数，不进入打卡要求。
        await _memoryService.RecordAsync(plan.StudentId, "zzz", "mk-zzz", ReviewRating.Again, DateTimeOffset.UtcNow.AddMinutes(-2));
        await SeedQuestionHistoryAsync(plan, "zzz", "mk-zzz", "wid-zzz", "mid-zzz");

        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(0, today.ReviewRequired);
        Assert.Equal(1, today.AllDueCount);

        for (var learned = 0; learned < 2; learned++)
        {
            var question = await LearnOneNewWordAsync(plan);
            await AnswerCorrectAsync(question);
        }

        today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.True(today.CompletedAt is not null);

        // 范围外到期词仍可复习（词库目标复用其题目历史）。
        var review = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, Day);
        Assert.NotNull(review.Question);
        Assert.Equal("zzz", review.Question!.WordKey);
    }

    // ===== 场景：多词义 / 跨书同键 / 未分类 =====

    [Fact]
    public async Task PolysemousWordIssuesAllMeaningsTogetherAndCountsOneWord()
    {
        _scopeReader.Entries =
        [
            Entry("w1", "m1"), Entry("w1", "m2"), Entry("w2", "m1"),
        ];
        var plan = await CreatePlanAsync(dailyNewWords: 3);

        var first = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day);
        Assert.NotNull(first.Question);
        Assert.Equal("w1", first.Question!.WordKey);
        // 一个单词的未学词义同一天一起出：两题同时落库；作答后下一题按批内顺序待答复用。
        Assert.Equal(2, await _dbContext.VocabIssuedQuestions.CountAsync());
        await AnswerCorrectAsync(first.Question!);
        var second = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day);
        Assert.NotNull(second.Question);
        Assert.Equal("w1", second.Question!.WordKey);
        Assert.NotEqual(first.Question!.Id, second.Question!.Id);

        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(0, today.NewWordsLearned);

        await AnswerCorrectAsync(second.Question!);
        today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(1, today.NewWordsLearned);
    }

    [Fact]
    public async Task CrossBookSameKeyCardExcludesWordFromNewSelection()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 3, dailyNewWords: 3);
        // 跨书同键（normalizedWord + meaningKey 相同）已有卡 → 不算新词。
        await _memoryService.RecordAsync(plan.StudentId, "w1", "mk-w1-m1", ReviewRating.Good, DateTimeOffset.UtcNow.AddDays(-1));

        var question = await LearnOneNewWordAsync(plan);
        Assert.Equal("w2", question.WordKey);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NewSelectionUsesSectionOrderAndSkipsLearnedAndPendingWords(bool unitScope)
    {
        string[] words = ["look after", "apple", "banana", "cherry", "pear"];
        string?[] sections = ["A", null, "other", null, "B"];
        var entries = words.Select((word, index) => new LexarborEntry(
            $"wid-{word}-m1", word, word, null, null, $"mid-{word}-m1", null,
            "meaning", $"mk-{word}-m1", null, [new LexarborEntryPosition("u1", 1, sections[index], null)])).ToList();
        var reader = new LexarborScopeEntryReader(new LexarborQuestionClientTests.StubCatalog(entries));
        _scopeReader.Entries = (await reader.ReadOrderedScopeEntriesAsync("book-1", unitScope ? ["u1"] : null)).ToList();
        var plan = await _planService.CreateAsync(Guid.NewGuid(), VocabPlanActor.AsStudent(), "book-1", unitScope ? ["u1"] : null, 5);
        await _memoryService.RecordAsync(plan.StudentId, "apple", "mk-apple-m1", ReviewRating.Good, DateTimeOffset.UtcNow.AddDays(-1));
        var pending = SeedQuestion(plan, "banana", "mk-banana-m1", "wid-banana-m1", "mid-banana-m1", DateTimeOffset.UtcNow);
        var pendingEntity = await _dbContext.VocabIssuedQuestions.SingleAsync(question => question.Id == pending.Id);
        pendingEntity.Kind = (int)VocabQuestionKind.Extra;
        await _dbContext.SaveChangesAsync();

        var first = await LearnOneNewWordAsync(plan);

        Assert.Equal("cherry", first.WordKey);
        await AnswerCorrectAsync(first);
        var second = await LearnOneNewWordAsync(plan);
        Assert.Equal("look after", second.WordKey);
        await AnswerCorrectAsync(second);
        var third = await LearnOneNewWordAsync(plan);
        Assert.Equal("pear", third.WordKey);
        Assert.Equal(["wid-cherry-m1", "wid-look after-m1", "wid-pear-m1"], _generator.Requests.Select(request => request.WordId));
        Assert.All(_generator.Requests, request => Assert.Equal(unitScope ? "u1" : null, request.UnitId));
        Assert.Null(pendingEntity.AnsweredAt);
        Assert.Equal(1, await _dbContext.VocabIssuedQuestions.CountAsync(question => question.WordKey == "banana"));
    }

    // 未分类词条按单词处理：由出题端口固定携带 sameEntryKind=true 承担
    // （请求体断言见 LexarborQuestionClientTests.QuestionIsParsedAndRequestCarriesScopeFields），
    // 词库侧对无位置词义按单词出题。

    // ===== 场景：再学一组与计划完成 =====

    [Fact]
    public async Task ExtraServesMoreWordsAfterCheckInAndCountsProgress()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 3, dailyNewWords: 2);

        // 打卡未完成时 extra → 409。
        await Assert.ThrowsAsync<VocabDayNotCompletedException>(
            () => _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day));

        for (var learned = 0; learned < 2; learned++)
        {
            var question = await LearnOneNewWordAsync(plan);
            await AnswerCorrectAsync(question);
        }

        var extra = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day);
        Assert.NotNull(extra.Question);
        Assert.Equal(VocabQuestionKind.Extra, extra.Question!.Kind);
        Assert.Equal("w3", extra.Question!.WordKey);
        await AnswerCorrectAsync(extra.Question!);

        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(3, today.NewWordsLearned);
        Assert.True(today.CompletedAt is not null);

        // 次日新词目标仍为每日数量（新的 PlanDay）。
        var tomorrow = await _service.GetTodayAsync(plan.StudentId, Day.AddDays(1));
        Assert.Equal(2, tomorrow.NewWordsTarget);
        Assert.Equal(0, tomorrow.NewWordsLearned);
    }

    [Fact]
    public async Task ScopeExhaustionCompletesPlanAndRefreshesTotalWords()
    {
        _scopeReader.Entries = [Entry("w1", "m1"), Entry("w2", "m1")];
        _planScopeCountReader.WordCountOverride = 3; // 计划创建时的旧快照（词库内容已变化）。
        var plan = await CreatePlanAsync(dailyNewWords: 2);
        Assert.Equal(3, plan.TotalWords);

        for (var learned = 0; learned < 2; learned++)
        {
            var question = await LearnOneNewWordAsync(plan);
            await AnswerCorrectAsync(question);
        }
        // 当日目标已达成（打卡完成），但计划完成尚未被发现：由下一次选词发现。
        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.True(today.CompletedAt is not null);

        // 再学一组触达选词器：范围学完 → 计划 Completed 并刷新 total_words。
        var outcome = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day);
        Assert.Null(outcome.Question);
        Assert.Equal("scope-exhausted", outcome.DoneReason);

        var finished = await _planService.GetStudentPlansAsync(plan.StudentId);
        Assert.Null(finished.Active);
        Assert.Equal(VocabPlanStatus.Completed, finished.LatestFinished!.Status);
        // total_words 刷新为当前范围词数。
        Assert.Equal(2, finished.LatestFinished!.TotalWords);

        // 计划已完成后入口 404（无 Active 计划）。
        await Assert.ThrowsAsync<VocabPlanNotFoundException>(() => _service.GetTodayAsync(plan.StudentId, Day));
    }

    // ===== 判分 =====

    [Fact]
    public async Task ScoringMapsWrongUnknownSlowAndNormalAnswers()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 4, dailyNewWords: 4);

        var wrong = await LearnOneNewWordAsync(plan);
        var wrongResult = await AnswerWrongAsync(wrong);
        Assert.Equal(VocabAttemptResult.Wrong, wrongResult.Result);
        Assert.Equal(ReviewRating.Again, wrongResult.Rating);

        var unknown = await LearnOneNewWordAsync(plan);
        var unknownResult = await _service.AnswerAsync(unknown.Id, plan.StudentId, null, unknown: true, 500, Day);
        Assert.Equal(VocabAttemptResult.Unknown, unknownResult.Result);
        Assert.Equal(ReviewRating.Again, unknownResult.Rating);
        Assert.Equal(unknown.CorrectOptionId, unknownResult.CorrectOptionId);

        var slow = await LearnOneNewWordAsync(plan);
        var slowResult = await AnswerCorrectAsync(slow, elapsedMs: 9000);
        Assert.Equal(ReviewRating.Hard, slowResult.Rating);

        var normal = await LearnOneNewWordAsync(plan);
        var normalResult = await AnswerCorrectAsync(normal, elapsedMs: 1200);
        Assert.Equal(ReviewRating.Good, normalResult.Rating);
    }

    [Fact]
    public async Task ServerElapsedFallbackBeatsClientUnderreport()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 1, dailyNewWords: 1);
        // 直接落一题签发于 10 分钟前的题（未过期，过期默认 30 分钟）。
        var seeded = SeedQuestion(plan, "w1", "mk-w1-m1", "wid-w1-m1", "mid-w1-m1",
            issuedAt: DateTimeOffset.UtcNow.AddMinutes(-10));

        var result = await _service.AnswerAsync(seeded.Id, plan.StudentId, seeded.CorrectOptionId, unknown: false, elapsedMs: 100, Day);

        // 客户端上报 100ms，服务端按 issuedAt→answeredAt 兜底取较大值 → Hard。
        Assert.Equal(ReviewRating.Hard, result.Rating);
        Assert.True((await _dbContext.VocabAttempts.SingleAsync()).ElapsedMs >= 600_000);
    }

    [Fact]
    public async Task DuplicateSubmitReturnsFirstResultAndScoresOnce()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 1, dailyNewWords: 1);
        var question = await LearnOneNewWordAsync(plan);

        var first = await AnswerCorrectAsync(question);
        var second = await AnswerWrongAsync(question);

        Assert.Equal(first.Result, second.Result);
        Assert.Equal(first.Rating, second.Rating);
        Assert.Equal(first.CorrectOptionId, second.CorrectOptionId);
        Assert.Equal(1, await _dbContext.VocabAttempts.CountAsync());
        // 卡只更新一次。
        Assert.Equal(1, (await _dbContext.MemoryCards.SingleAsync()).Reps);
    }

    [Fact]
    public async Task ExpiredQuestionIsRejectedWithNoStateChange()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 1, dailyNewWords: 1);
        var seeded = SeedQuestion(plan, "w1", "mk-w1-m1", "wid-w1-m1", "mid-w1-m1",
            issuedAt: DateTimeOffset.UtcNow.AddHours(-1));

        await Assert.ThrowsAsync<VocabQuestionExpiredException>(
            () => _service.AnswerAsync(seeded.Id, plan.StudentId, seeded.CorrectOptionId, unknown: false, 100, Day));

        Assert.Equal(0, await _dbContext.VocabAttempts.CountAsync());
        Assert.Equal(0, await _dbContext.MemoryCards.CountAsync());
    }

    [Fact]
    public async Task UnknownQuestionOrForeignStudentIsNotFound()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 1, dailyNewWords: 1);
        var question = await LearnOneNewWordAsync(plan);

        await Assert.ThrowsAsync<VocabQuestionNotFoundException>(
            () => _service.AnswerAsync(Guid.NewGuid(), plan.StudentId, question.CorrectOptionId, unknown: false, 100, Day));
        await Assert.ThrowsAsync<VocabQuestionNotFoundException>(
            () => _service.AnswerAsync(question.Id, Guid.NewGuid(), question.CorrectOptionId, unknown: false, 100, Day));
    }

    // ===== 出题容错 =====

    [Fact]
    public async Task UnitFailureRetriesOnceWithoutUnitThenSucceeds()
    {
        _scopeReader.Entries = [Entry("w1", "m1", unitId: "u1"), Entry("w2", "m1", unitId: "u1")];
        var plan = await _planService.CreateAsync(Guid.NewGuid(), VocabPlanActor.AsStudent(), "book-1", ["u1"], 2);
        _generator.FailForUnitIds.Add("u1");

        var question = await LearnOneNewWordAsync(plan);

        Assert.NotNull(question);
        Assert.Equal(["u1", null], _generator.Requests.Select(request => request.UnitId).ToList());
    }

    [Fact]
    public async Task PersistentlyFailingMeaningIsSkippedAndNextWordServed()
    {
        _scopeReader.Entries = [Entry("w1", "m1"), Entry("w2", "m1")];
        _generator.FailForWordIds.Add("wid-w1-m1");
        var plan = await CreatePlanAsync(dailyNewWords: 2);

        var question = await LearnOneNewWordAsync(plan);

        Assert.Equal("w2", question.WordKey);
        Assert.Equal(2, _generator.Requests.Count); // w1 尝试（带重试）后跳过，w2 成功。
    }

    [Fact]
    public async Task CatalogUnavailableOnNextLeavesNoStateChange()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 1, dailyNewWords: 1);
        _generator.Unavailable = true;

        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(
            () => _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day));

        Assert.Equal(0, await _dbContext.VocabIssuedQuestions.CountAsync());
        Assert.Equal(0, await _dbContext.VocabPlanDays.CountAsync());
        Assert.Equal(0, await _dbContext.MemoryCards.CountAsync());
    }

    [Fact]
    public async Task CatalogUnavailableOnTodayLeavesNoDayRow()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 1, dailyNewWords: 1);
        _scopeReader.Unavailable = true;

        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(
            () => _service.GetTodayAsync(plan.StudentId, Day));

        Assert.Equal(0, await _dbContext.VocabPlanDays.CountAsync());
    }

    [Fact]
    public async Task AnswerStillWorksWhenCatalogIsDown()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 1, dailyNewWords: 1);
        var question = await LearnOneNewWordAsync(plan);
        _scopeReader.Unavailable = true;

        // 已发出的题仍可判分；当日行以空快照落库（不阻塞判分）。
        var result = await AnswerCorrectAsync(question);

        Assert.Equal(ReviewRating.Good, result.Rating);
        Assert.Equal(1, await _dbContext.VocabPlanDays.CountAsync());
    }

    // ===== 本地日期归属 =====

    [Fact]
    public async Task DifferentLocalDatesMapToSeparatePlanDays()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 2, dailyNewWords: 2);

        var first = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day);
        await _service.AnswerAsync(first.Question!.Id, plan.StudentId, first.Question.CorrectOptionId, unknown: false, 100, Day);
        var second = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day);
        // 跨零点作答：按请求 localDate 归属前一天，两个 PlanDay 各记 1 个新词、互不补齐。
        await _service.AnswerAsync(second.Question!.Id, plan.StudentId, second.Question.CorrectOptionId, unknown: false, 100, Day.AddDays(-1));

        Assert.Equal(2, await _dbContext.VocabPlanDays.CountAsync());
        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        var earlier = await _service.GetTodayAsync(plan.StudentId, Day.AddDays(-1));
        Assert.Equal(1, today.NewWordsLearned);
        Assert.Equal(1, earlier.NewWordsLearned);
        Assert.False(earlier.CompletedAt is not null);
    }

    [Fact]
    public async Task CompletedDayIsNotRewrittenByLaterRequests()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 3, dailyNewWords: 1);

        var question = await LearnOneNewWordAsync(plan);
        await AnswerCorrectAsync(question);
        var completedAt = (await _service.GetTodayAsync(plan.StudentId, Day)).CompletedAt;
        Assert.NotNull(completedAt);

        // 打卡完成后的再学一组计入同日进度，但 completedAt 不变。
        var extra = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day);
        await AnswerCorrectAsync(extra.Question!);
        var after = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(2, after.NewWordsLearned);
        Assert.Equal(completedAt, after.CompletedAt);
    }

    [Fact]
    public async Task NoActivePlanTodayIsRejected()
    {
        var student = Guid.NewGuid();
        await Assert.ThrowsAsync<VocabPlanNotFoundException>(() => _service.GetTodayAsync(student, Day));
        await Assert.ThrowsAsync<VocabPlanNotFoundException>(
            () => _service.GetNextAsync(student, VocabQuestionMode.New, Day));
    }

    // ===== 测试基建 =====

    private VocabIssuedQuestionModel SeedQuestion(
        VocabPlanModel plan, string wordKey, string meaningKey, string wordId, string meaningId, DateTimeOffset issuedAt)
    {
        var question = new VocabIssuedQuestionModel
        {
            Id = Guid.NewGuid(),
            StudentId = plan.StudentId,
            PlanId = plan.Id,
            Kind = VocabQuestionKind.New,
            WordKey = wordKey,
            MeaningKey = meaningKey,
            WordId = wordId,
            MeaningId = meaningId,
            BookId = plan.BookId,
            UnitId = null,
            Direction = VocabQuestionDirection.EnglishToChinese,
            Prompt = $"prompt-{wordKey}",
            Options =
            [
                new VocabQuestionOption(Guid.NewGuid(), "opt-1"),
                new VocabQuestionOption(Guid.NewGuid(), "opt-2"),
                new VocabQuestionOption(Guid.NewGuid(), "opt-3"),
                new VocabQuestionOption(Guid.NewGuid(), "opt-4"),
            ],
            CorrectOptionId = Guid.Empty,
            IssuedAt = issuedAt,
            ExpiresAt = issuedAt.AddMinutes(30),
        };
        question.CorrectOptionId = question.Options[1].OptionId;
        _dbContext.VocabIssuedQuestions.Add(new Database.Entities.VocabIssuedQuestionEntity
        {
            Id = question.Id,
            StudentId = question.StudentId,
            PlanId = question.PlanId,
            Kind = (int)question.Kind,
            WordKey = question.WordKey,
            MeaningKey = question.MeaningKey,
            WordId = question.WordId,
            MeaningId = question.MeaningId,
            BookId = question.BookId,
            UnitId = null,
            Direction = (int)question.Direction,
            Prompt = question.Prompt,
            OptionsSnapshot = System.Text.Json.JsonSerializer.Serialize(
                question.Options.Select(option => new { optionId = option.OptionId.ToString("N"), text = option.Text })),
            CorrectOptionId = question.CorrectOptionId,
            IssuedAt = question.IssuedAt,
            ExpiresAt = question.ExpiresAt,
        });
        _dbContext.SaveChanges();
        return question;
    }

    /// <summary>为到期卡补一行已发题目历史（复习发题复用词库定位）。</summary>
    private async Task SeedQuestionHistoryAsync(
        VocabPlanModel plan, string wordKey, string meaningKey, string wordId, string meaningId)
    {
        var seeded = SeedQuestion(plan, wordKey, meaningKey, wordId, meaningId, DateTimeOffset.UtcNow.AddDays(-3));
        seeded.AnsweredAt = DateTimeOffset.UtcNow.AddDays(-3).AddMinutes(1);
        var entity = await _dbContext.VocabIssuedQuestions.SingleAsync(question => question.Id == seeded.Id);
        entity.AnsweredAt = seeded.AnsweredAt;
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>计划范围读取端口 stub：默认取范围词条数，可覆盖为不同值（测试 total_words 刷新）。</summary>
    private sealed class PlanScopeCountReader(StubScopeEntryReader reader) : IVocabularyPlanScopeReader
    {
        public int? WordCountOverride { get; set; }

        public Task<VocabularyPlanScope> ReadScopeAsync(string bookId, IReadOnlyList<string>? unitIds, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new VocabularyPlanScope(WordCountOverride ?? reader.Entries.Count));
        }
    }

    private sealed class StubScopeEntryReader : IVocabularyScopeEntryReader
    {
        public List<VocabularyScopeEntry> Entries { get; set; } = [];

        public bool Unavailable { get; set; }

        public Task<IReadOnlyList<VocabularyScopeEntry>> ReadOrderedScopeEntriesAsync(
            string bookId, IReadOnlyList<string>? unitIds, CancellationToken cancellationToken = default)
        {
            if (Unavailable)
            {
                throw new VocabCatalogUnavailableException();
            }
            return Task.FromResult((IReadOnlyList<VocabularyScopeEntry>)Entries);
        }
    }

    private sealed class StubQuestionGenerator : IVocabularyQuestionGenerator
    {
        private int _counter;

        public List<VocabQuestionSpec> Requests { get; } = [];

        public HashSet<string> FailForUnitIds { get; } = [];

        public HashSet<string> FailForWordIds { get; } = [];

        public bool Unavailable { get; set; }

        public Task<VocabGeneratedQuestion?> CreateAsync(VocabQuestionSpec spec, CancellationToken cancellationToken = default)
        {
            Requests.Add(spec);
            if (Unavailable)
            {
                throw new VocabCatalogUnavailableException();
            }
            if (spec.UnitId is not null && FailForUnitIds.Contains(spec.UnitId))
            {
                return Task.FromResult<VocabGeneratedQuestion?>(null);
            }
            if (FailForWordIds.Contains(spec.WordId))
            {
                return Task.FromResult<VocabGeneratedQuestion?>(null);
            }

            var counter = _counter++;
            var question = new VocabGeneratedQuestion(
                $"prompt-{spec.WordId}-{spec.MeaningId}-{spec.ChineseToEnglish}",
                Enumerable.Range(0, 4)
                    .Select(index => new VocabGeneratedOption($"option-{counter}-{index}", index == 1))
                    .ToList());
            return Task.FromResult<VocabGeneratedQuestion?>(question);
        }
    }
}
