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
public sealed partial class VocabularyLearningServiceTests : IDisposable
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
            new VocabPlanDayRepository(_dbContext),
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

    private VocabularyLearningService CreateService(VocabularyLearningOptions? options = null) => new(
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
        Options.Create(options ?? new VocabularyLearningOptions()));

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
    public async Task NewAndExtraWordsRequestNewModeAndKeepEnglishToChinese()
    {
        _scopeReader.Entries = [Entry("explode", "burst"), Entry("look after", "care")];
        var plan = await CreatePlanAsync(1);
        var first = (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day)).Question!;
        Assert.Equal(VocabQuestionDirection.EnglishToChinese, first.Direction);
        await _service.AnswerAsync(first.Id, plan.StudentId, first.CorrectOptionId, false, 100, Day);
        var extra = (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day)).Question!;
        Assert.Equal(VocabQuestionKind.Extra, extra.Kind);
        Assert.Equal(VocabQuestionDirection.EnglishToChinese, extra.Direction);
        Assert.Equal(2, _generator.Requests.Count);
        Assert.All(_generator.Requests, request => Assert.Equal(VocabGenerationMode.New, request.Mode));
        Assert.Equal(["wid-explode-burst", "wid-look after-care"], _generator.Requests.Select(request => request.WordId));
        Assert.All(_generator.Requests, request => Assert.Equal("book-1", request.BookId));
    }

    [Theory]
    [InlineData(VocabQuestionDirection.ChineseToEnglish)]
    [InlineData(VocabQuestionDirection.FillLetters)]
    public async Task NewModeAnswerWithAnotherTypeIsCatalogFailureWithoutWrites(VocabQuestionDirection direction)
    {
        _scopeReader.Entries = [Entry("explode", "burst")];
        var plan = await CreatePlanAsync(1);
        _generator.NewDirection = direction;

        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day));

        _dbContext.ChangeTracker.Clear();
        Assert.Empty(_dbContext.VocabIssuedQuestions);
        Assert.Empty(_dbContext.VocabPlanDays);
        Assert.Single(_generator.Requests);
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
        Assert.Equal("daily-learning-completed", done.DoneReason);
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
    public async Task OutOfScopeDueCardIsIncludedInDailyReview()
    {
        var plan = await CreatePlanWithWordsAsync(wordCount: 5, dailyNewWords: 2);
        // 范围外（zzz 书）的到期卡：计入全部到期数，不进入打卡要求。
        await _memoryService.RecordAsync(plan.StudentId, "zzz", "mk-zzz", ReviewRating.Again, DateTimeOffset.UtcNow.AddMinutes(-2));
        await SeedQuestionHistoryAsync(plan, "zzz", "mk-zzz", "wid-zzz", "mid-zzz");

        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(1, today.ReviewRequired);
        Assert.Equal(1, today.AllDueCount);
        for (var learned = 0; learned < 2; learned++) await AnswerCorrectAsync(await LearnOneNewWordAsync(plan));
        Assert.Null((await _service.GetTodayAsync(plan.StudentId, Day)).CompletedAt);
        var review = (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, Day)).Question!;
        Assert.Equal("zzz", review.WordKey);
        await AnswerCorrectAsync(review);
        Assert.NotNull((await _service.GetTodayAsync(plan.StudentId, Day)).CompletedAt);
        Assert.Equal("daily-reviews-completed", (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, Day)).DoneReason);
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
    public async Task ScopeExhaustionKeepsPlanActiveAndRefreshesTotalWords()
    {
        // 端到端场景 9：最后一个新词学完 → 计划保持 Active，不写 PlanChange，只刷新 total_words。
        _scopeReader.Entries = [Entry("w1", "m1"), Entry("w2", "m1")];
        _planScopeCountReader.WordCountOverride = 3; // 计划创建时的旧快照（词库内容已变化）。
        var plan = await CreatePlanAsync(dailyNewWords: 2);
        Assert.Equal(3, plan.TotalWords);

        for (var learned = 0; learned < 2; learned++)
        {
            var question = await LearnOneNewWordAsync(plan);
            await AnswerCorrectAsync(question);
        }
        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.True(today.CompletedAt is not null);

        // 再学一组触达选词器：范围学完 → 计划仍进行，当日记新词已学完。
        var outcome = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day);
        Assert.Null(outcome.Question);
        Assert.Equal("scope-exhausted", outcome.DoneReason);

        var plans = await _planService.GetStudentPlanAsync(plan.StudentId);
        Assert.Equal(plan.Id, plans!.Id);
        Assert.Equal(VocabPlanStatus.Active, plans.Status);
        Assert.Equal(2, plans.TotalWords);
        Assert.Equal([VocabPlanChangeActions.Create],
            await _dbContext.VocabPlanChanges.Select(c => c.Action).ToListAsync());
        Assert.True((await _service.GetTodayAsync(plan.StudentId, Day)).NewWordsExhausted);

        // 再次取新词不再读词库：当日已确认没有可学新词。
        _scopeReader.Unavailable = true;
        Assert.Equal("scope-exhausted", (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day)).DoneReason);
    }

    [Fact]
    public async Task FewerNewWordsThanTargetCheckInWhenScopeRunsOut()
    {
        // 端到端场景 24：每日 20 个、范围只剩 3 个新词 → 学完 3 个即打卡。
        var plan = await CreatePlanWithWordsAsync(wordCount: 3, dailyNewWords: 20);
        for (var learned = 0; learned < 3; learned++)
        {
            await AnswerCorrectAsync(await LearnOneNewWordAsync(plan));
        }

        var done = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day);
        Assert.Equal("scope-exhausted", done.DoneReason);
        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(3, today.NewWordsLearned);
        Assert.True(today.NewWordsExhausted);
        Assert.NotNull(today.CompletedAt);
    }

    [Fact]
    public async Task NoTaskDayStaysFixedAndExpandedScopeStartsNextDay()
    {
        // 端到端场景 25：新词已学完、没有范围内到期复习 → 不打卡；追加 book-B 并学完当日新词 → 打卡。
        var plan = await CreatePlanWithWordsAsync(wordCount: 1, dailyNewWords: 2);
        await AnswerCorrectAsync(await LearnOneNewWordAsync(plan));
        var tomorrow = Day.AddDays(1);

        var noTask = await _service.GetTodayAsync(plan.StudentId, tomorrow);
        Assert.True(noTask.NewWordsExhausted);
        Assert.Equal(1, noTask.ReviewRequired);
        Assert.Null(noTask.CompletedAt);
        Assert.Equal("scope-exhausted", (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, tomorrow)).DoneReason);

        _scopeReader.Entries = [.. _scopeReader.Entries, Entry("b1", "m1"), Entry("b2", "m1"), Entry("b3", "m1")];
        var current = (await _planService.GetStudentPlanAsync(plan.StudentId))!;
        await _planService.UpdateAsync(current.Id, VocabPlanActor.AsStudent(), current.Version,
            [.. current.Segments, new VocabPlanSegment("book-2", null)], null);

        var expanded = await _service.GetTodayAsync(plan.StudentId, tomorrow);
        Assert.False(expanded.NewWordsExhausted);
        Assert.Null((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, tomorrow)).Question);
        Assert.Null((await _service.GetTodayAsync(plan.StudentId, tomorrow)).CompletedAt);
        var nextDay = tomorrow.AddDays(1);
        var first = (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, nextDay)).Question!;
        Assert.Equal("b1", first.WordKey);
        await AnswerCorrectAsync(first, nextDay);
        Assert.Null((await _service.GetTodayAsync(plan.StudentId, nextDay)).CompletedAt);
        await AnswerCorrectAsync((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, nextDay)).Question!, nextDay);
        while ((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, nextDay)).Question is { } review)
            await AnswerCorrectAsync(review, nextDay);
        Assert.NotNull((await _service.GetTodayAsync(plan.StudentId, nextDay)).CompletedAt);
    }

    [Fact]
    public async Task ExhaustedScopeChecksInAfterInScopeReviewsAlone()
    {
        // 端到端场景 26：新词已学完、当天有范围内到期卡 → 复习完即打卡，不要求新词。
        var plan = await CreatePlanWithWordsAsync(wordCount: 1, dailyNewWords: 20);
        await AnswerCorrectAsync(await LearnOneNewWordAsync(plan));
        await _memoryService.RecordAsync(plan.StudentId, "w1", "mk-w1-m1", ReviewRating.Again, DateTimeOffset.UtcNow.AddMinutes(-2), plan.Id);
        var tomorrow = Day.AddDays(1);

        var today = await _service.GetTodayAsync(plan.StudentId, tomorrow);
        Assert.True(today.NewWordsExhausted);
        Assert.Equal(1, today.ReviewRequired);
        Assert.Null(today.CompletedAt);

        var review = (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, tomorrow)).Question!;
        await AnswerCorrectAsync(review, tomorrow);
        today = await _service.GetTodayAsync(plan.StudentId, tomorrow);
        Assert.Equal(0, today.NewWordsLearned);
        Assert.NotNull(today.CompletedAt);
    }

    [Fact]
    public async Task ExpandingScopeAfterReviewOnlyCheckInLetsExtraServeTheNewBook()
    {
        // Review-only check-in on an exhausted scope, then the student adds book-2 as prompted:
        // 再学一组 serves the new book's word, today no longer reports exhausted, and the check-in time stays.
        var plan = await CreatePlanWithWordsAsync(wordCount: 1, dailyNewWords: 20);
        await AnswerCorrectAsync(await LearnOneNewWordAsync(plan));
        await _memoryService.RecordAsync(plan.StudentId, "w1", "mk-w1-m1", ReviewRating.Again, DateTimeOffset.UtcNow.AddMinutes(-2), plan.Id);
        var tomorrow = Day.AddDays(1);
        Assert.True((await _service.GetTodayAsync(plan.StudentId, tomorrow)).NewWordsExhausted);
        await AnswerCorrectAsync((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, tomorrow)).Question!, tomorrow);
        var checkedIn = await _service.GetTodayAsync(plan.StudentId, tomorrow);
        Assert.NotNull(checkedIn.CompletedAt);
        Assert.Equal("scope-exhausted", (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, tomorrow)).DoneReason);

        _scopeReader.Entries = [.. _scopeReader.Entries, Entry("b1", "m1")];
        var current = (await _planService.GetStudentPlanAsync(plan.StudentId))!;
        await _planService.UpdateAsync(current.Id, VocabPlanActor.AsStudent(), current.Version,
            [.. current.Segments, new VocabPlanSegment("book-2", null)], null);

        var expanded = await _service.GetTodayAsync(plan.StudentId, tomorrow);
        Assert.False(expanded.NewWordsExhausted);
        Assert.Equal(checkedIn.CompletedAt, expanded.CompletedAt);
        var extra = (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, tomorrow)).Question!;
        Assert.Equal("b1", extra.WordKey);
        Assert.Equal(VocabQuestionKind.Extra, extra.Kind);
        await AnswerCorrectAsync(extra, tomorrow);
        var after = await _service.GetTodayAsync(plan.StudentId, tomorrow);
        Assert.Equal(1, after.NewWordsLearned);
        Assert.Equal(checkedIn.CompletedAt, after.CompletedAt);
    }

    [Fact]
    public async Task NewWordsFollowBookSegmentOrderWithEachSegmentsBookAndUnits()
    {
        var reader = new BookScopeEntryReader();
        reader.Books["book-a"] = [Entry("shared", "m1", "ua1"), Entry("a1", "m1", "ua1")];
        reader.Books["book-b"] = [Entry("b1", "m1"), Entry("shared", "m1")];
        _planScopeCountReader.WordCountOverride = 3;
        var service = new VocabularyLearningService(
            new StudentProfileRepository(_dbContext), new VocabPlanRepository(_dbContext), new VocabPlanDayRepository(_dbContext),
            _questionRepo, new VocabAttemptRepository(_dbContext), new MemoryCardRepository(_dbContext), _memoryService, _planService,
            reader, _generator, new UnitOfWork(_dbContext), Options.Create(new VocabularyLearningOptions()));
        var plan = await _planService.CreateAsync(Guid.NewGuid(), VocabPlanActor.AsStudent(),
            [new VocabPlanSegment("book-a", ["ua1"]), new VocabPlanSegment("book-b", null)], 10);

        var issued = new List<VocabIssuedQuestionModel>();
        for (var index = 0; index < 3; index++)
        {
            var question = (await service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day)).Question!;
            issued.Add(question);
            await service.AnswerAsync(question.Id, question.StudentId, question.CorrectOptionId, unknown: false, 100, Day);
        }

        // The word shared by both books is learned once, from the first segment that contains it.
        Assert.Equal(["shared", "a1", "b1"], issued.Select(q => q.WordKey));
        Assert.Equal(["book-a", "book-a", "book-b"], issued.Select(q => q.BookId));
        Assert.Equal(["ua1", "ua1", null], issued.Select(q => q.UnitId));
        Assert.Equal("scope-exhausted", (await service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day)).DoneReason);
    }

    [Theory]
    [InlineData(20, 100, false)]
    [InlineData(3, 100, false)]
    [InlineData(3, 100, true)]
    [InlineData(0, 100, false)]
    [InlineData(3, 4, false)]
    [InlineData(0, 0, false)]
    public async Task DailyGroupsHaveIndependentLimitsAndNeverShareReviewWords(int newCount, int oldCount, bool reviewFirst)
    {
        const int limit = 20;
        _scopeReader.Entries = Enumerable.Range(1, newCount).Select(i => Entry($"new-{i}", "m1"))
            .Concat(Enumerable.Range(1, oldCount).Select(i => Entry($"old-{i}", "m1"))).ToList();
        if (_scopeReader.Entries.Count == 0) _scopeReader.Entries.Add(Entry("removed", "m1"));
        var plan = await CreatePlanAsync(limit);
        if (newCount == 0 && oldCount == 0) _scopeReader.Entries.Clear();
        for (var i = 1; i <= oldCount; i++)
        {
            var word = $"old-{i}";
            await _memoryService.RecordAsync(plan.StudentId, word, $"mk-{word}-m1", ReviewRating.Again,
                DateTimeOffset.UtcNow.AddDays(-2).AddSeconds(i), plan.Id);
            await SeedQuestionHistoryAsync(plan, word, $"mk-{word}-m1", $"wid-{word}-m1", $"mid-{word}-m1");
        }
        var initial = await _service.GetTodayAsync(plan.StudentId, Day);
        var reviewCount = Math.Min(limit, oldCount);
        var fillCount = Math.Min(limit - newCount, Math.Max(0, oldCount - limit));
        Assert.Equal(reviewCount, initial.ReviewRequired);
        Assert.Equal(fillCount, initial.FillReviewRequired);
        Assert.Equal(newCount + fillCount, initial.LearningRequired);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mode in reviewFirst ? new[] { VocabQuestionMode.Review, VocabQuestionMode.New } : new[] { VocabQuestionMode.New, VocabQuestionMode.Review })
        {
            var count = 0;
            while (true)
            {
                // Round-trip the saved lists and pending question after every request, as on another device.
                _dbContext.ChangeTracker.Clear();
                var service = CreateService();
                var next = await service.GetNextAsync(plan.StudentId, mode, Day);
                if (next.Question is not { } question) break;
                Assert.True(seen.Add(question.WordKey), "The two daily groups must not repeat a word.");
                Assert.Equal(question.Id, (await service.GetNextAsync(plan.StudentId, mode, Day)).Question!.Id);
                await service.AnswerAsync(question.Id, plan.StudentId, null, true, 100, Day);
                Assert.True(++count <= limit);
            }
        }
        // Every card here is still learning (rated Again), so its reviews, including learning-group fill reviews,
        // ask for choice-only new mode like the new words; graduated cards are covered by ReviewsAskForChoiceOnlyUntilTheCardGraduates.
        Assert.Equal(seen.Count, _generator.Requests.Count);
        Assert.All(_generator.Requests, request => Assert.Equal(VocabGenerationMode.New, request.Mode));
        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(newCount, today.NewWordsLearned);
        Assert.Equal(newCount + fillCount, today.LearningCompleted);
        Assert.Equal(reviewCount, today.ReviewCompleted);
        Assert.Equal(newCount + fillCount + reviewCount, seen.Count);
        Assert.Equal(seen.Count > 0, today.CompletedAt is not null);
        Assert.Null((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day)).Question);
        Assert.Null((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, Day)).Question);
    }

    [Fact]
    public async Task ReviewLimitCountsDistinctWordsAndWaitsForAllDueMeanings()
    {
        _scopeReader.Entries = [Entry("old", "m1"), Entry("old", "m2"), Entry("fill", "m1")];
        var plan = await CreatePlanAsync(1);
        foreach (var entry in _scopeReader.Entries)
        {
            await _memoryService.RecordAsync(plan.StudentId, entry.NormalizedWord, entry.MeaningKey,
                ReviewRating.Again, DateTimeOffset.UtcNow.AddDays(-1), plan.Id);
            await SeedQuestionHistoryAsync(plan, entry.NormalizedWord, entry.MeaningKey, entry.WordId, entry.MeaningId);
        }
        Assert.Equal(1, (await _service.GetTodayAsync(plan.StudentId, Day)).ReviewRequired);
        var first = (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, Day)).Question!;
        Assert.Equal("old", first.WordKey);
        await AnswerWrongAsync(first);
        Assert.Equal(0, (await _service.GetTodayAsync(plan.StudentId, Day)).ReviewCompleted);
        await AnswerWrongAsync((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, Day)).Question!);
        Assert.Equal(1, (await _service.GetTodayAsync(plan.StudentId, Day)).ReviewCompleted);
        Assert.Null((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, Day)).Question);
        Assert.Null((await _service.GetTodayAsync(plan.StudentId, Day)).CompletedAt);
        var fill = (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day)).Question!;
        Assert.Equal(VocabQuestionKind.Review, fill.Kind);
        Assert.Equal("fill", fill.WordKey);
        await AnswerWrongAsync(fill);
        Assert.NotNull((await _service.GetTodayAsync(plan.StudentId, Day)).CompletedAt);
        Assert.Equal(0, (await _service.GetTodayAsync(plan.StudentId, Day)).NewWordsLearned);
    }

    [Fact]
    public async Task DueSnapshotScansPastFiveHundredOutOfScopeCardsAndStaysFixed()
    {
        _scopeReader.Entries = [Entry("inside", "m1")];
        var plan = await CreatePlanAsync(1);
        for (var i = 0; i < 501; i++)
            await _memoryService.RecordAsync(plan.StudentId, $"outside-{i}", "meaning", ReviewRating.Again, DateTimeOffset.UtcNow.AddDays(-3));
        await _memoryService.RecordAsync(plan.StudentId, "inside", "mk-inside-m1", ReviewRating.Again, DateTimeOffset.UtcNow.AddDays(-2));
        Assert.Equal(1, (await _service.GetTodayAsync(plan.StudentId, Day)).ReviewRequired);
        _scopeReader.Entries.Add(Entry("later", "m1"));
        await _memoryService.RecordAsync(plan.StudentId, "later", "mk-later-m1", ReviewRating.Again, DateTimeOffset.UtcNow.AddDays(-1));
        var day = await new VocabPlanDayRepository(_dbContext).FindAsync(plan.Id, Day);
        Assert.Single(day!.DueInScope);
        Assert.Equal("outside-0", day.DueInScope[0].WordKey);
        Assert.Equal(1, (await _service.GetTodayAsync(plan.StudentId, Day)).ReviewRequired);
    }

    [Fact]
    public async Task LegacyCompletedDaysKeepTheirFactsAndUnfinishedDaysKeepProgress()
    {
        var plan = await CreatePlanWithWordsAsync(4, 2);
        var completedAt = DateTimeOffset.UtcNow.AddDays(-1);
        var repository = new VocabPlanDayRepository(_dbContext);
        await repository.AddAsync(new VocabPlanDayModel
        {
            PlanId = plan.Id, LocalDate = Day.AddDays(-1), NewWordsTarget = 2, NewWordsLearned = 2,
            CompletedAt = completedAt, CreatedAt = completedAt, UpdatedAt = completedAt,
        });
        await repository.AddAsync(new VocabPlanDayModel
        {
            PlanId = plan.Id, LocalDate = Day, NewWordsTarget = 2, NewWordsLearned = 1,
            CreatedAt = completedAt, UpdatedAt = completedAt,
        });
        await _dbContext.SaveChangesAsync();
        Assert.Equal(completedAt, (await _service.GetTodayAsync(plan.StudentId, Day.AddDays(-1))).CompletedAt);
        Assert.Null((await repository.FindAsync(plan.Id, Day.AddDays(-1)))!.Tasks);
        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(1, today.NewWordsLearned);
        Assert.Equal(1, today.LearningCompleted);
        Assert.Equal(2, today.LearningRequired);
        await AnswerCorrectAsync((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day)).Question!);
        Assert.NotNull((await _service.GetTodayAsync(plan.StudentId, Day)).CompletedAt);
    }

    [Fact]
    public async Task DailyNewWordsKeepSavedBookAndOrderAfterSameDayPlanChange()
    {
        _scopeReader.Entries = [Entry("old-a", "m1"), Entry("old-b", "m1")];
        var plan = await CreatePlanAsync(2);
        await _service.GetTodayAsync(plan.StudentId, Day);
        _scopeReader.Entries = [Entry("changed-a", "m1"), Entry("changed-b", "m1")];
        await _planService.UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), plan.Version,
            [new VocabPlanSegment("book-2", null)], 3);
        foreach (var word in new[] { "old-a", "old-b" })
        {
            var question = (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day)).Question!;
            Assert.Equal(word, question.WordKey);
            Assert.Equal("book-1", question.BookId);
            await AnswerCorrectAsync(question);
        }
        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(2, today.NewWordsTarget);
        Assert.NotNull(today.CompletedAt);
        var next = (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day.AddDays(1))).Question!;
        Assert.Equal("changed-a", next.WordKey);
        Assert.Equal("book-2", next.BookId);
    }

    [Fact]
    public async Task LegacyConversionDefersDuringCatalogFailureAndPreservesAnswerProgress()
    {
        var plan = await CreatePlanWithWordsAsync(4, 2);
        var keys = new[] { new CardKey("w3", "mk-w3-m1"), new CardKey("w4", "mk-w4-m1") };
        foreach (var key in keys)
            await _memoryService.RecordAsync(plan.StudentId, key.WordKey, key.MeaningKey, ReviewRating.Good, DateTimeOffset.UtcNow.AddDays(-1));
        await new VocabPlanDayRepository(_dbContext).AddAsync(new VocabPlanDayModel
        {
            PlanId = plan.Id, LocalDate = Day, NewWordsTarget = 2, NewWordsLearned = 1,
            DueInScope = keys.ToList(), ReviewedInScope = [keys[0]],
            CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
        });
        await _dbContext.SaveChangesAsync();
        var question = SeedQuestion(plan, "w2", "mk-w2-m1", "wid-w2-m1", "mid-w2-m1", DateTimeOffset.UtcNow);
        _scopeReader.Unavailable = true;
        await AnswerCorrectAsync(question);
        var saved = (await new VocabPlanDayRepository(_dbContext).FindAsync(plan.Id, Day))!;
        Assert.Null(saved.Tasks);
        Assert.Equal(2, saved.NewWordsLearned);
        Assert.Equal(keys, saved.DueInScope);
        Assert.Equal([keys[0]], saved.ReviewedInScope);
        Assert.Null(saved.CompletedAt);
        _scopeReader.Unavailable = false;
        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(2, today.NewWordsLearned);
        Assert.Equal(2, today.ReviewRequired);
        Assert.Equal(1, today.ReviewCompleted);
        Assert.NotNull((await new VocabPlanDayRepository(_dbContext).FindAsync(plan.Id, Day))!.Tasks);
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
        // A third word keeps the scope from running out, so neither day is completed by exhaustion.
        var plan = await CreatePlanWithWordsAsync(wordCount: 3, dailyNewWords: 2);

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

        public Task<VocabularyPlanScope> ReadScopeAsync(IReadOnlyList<VocabPlanSegment> segments, CancellationToken cancellationToken = default)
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

    private sealed class BookScopeEntryReader : IVocabularyScopeEntryReader
    {
        public Dictionary<string, List<VocabularyScopeEntry>> Books { get; } = [];

        public Task<IReadOnlyList<VocabularyScopeEntry>> ReadOrderedScopeEntriesAsync(
            string bookId, IReadOnlyList<string>? unitIds, CancellationToken cancellationToken = default) =>
            Task.FromResult((IReadOnlyList<VocabularyScopeEntry>)Books[bookId]);
    }

    private sealed class StubQuestionGenerator : IVocabularyQuestionGenerator
    {
        private int _counter;

        public List<VocabQuestionSpec> Requests { get; } = [];

        public HashSet<string> FailForUnitIds { get; } = [];

        public HashSet<string> FailForWordIds { get; } = [];

        /// <summary>Word IDs with no choice question in new mode (for example no distractors).</summary>
        public HashSet<string> FailNewModeForWordIds { get; } = [];

        public bool Unavailable { get; set; }

        /// <summary>Type returned for new-mode requests; a correct provider always returns EnglishToChinese.</summary>
        public VocabQuestionDirection NewDirection { get; set; } = VocabQuestionDirection.EnglishToChinese;

        /// <summary>Type returned for review-mode requests.</summary>
        public VocabQuestionDirection ReviewDirection { get; set; } = VocabQuestionDirection.EnglishToChinese;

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
            if (FailForWordIds.Contains(spec.WordId) || (spec.Mode == VocabGenerationMode.New && FailNewModeForWordIds.Contains(spec.WordId)))
            {
                return Task.FromResult<VocabGeneratedQuestion?>(null);
            }

            var counter = _counter++;
            var direction = spec.Mode == VocabGenerationMode.New ? NewDirection : ReviewDirection;
            var question = direction == VocabQuestionDirection.FillLetters
                ? new VocabGeneratedQuestion(direction, $"prompt-{spec.WordId}", [], ["a", null, "c"], "abc")
                : new VocabGeneratedQuestion(direction,
                    $"prompt-{spec.WordId}-{spec.MeaningId}-{spec.Mode}",
                    Enumerable.Range(0, 4)
                        .Select(index => new VocabGeneratedOption($"option-{counter}-{index}", index == 1))
                        .ToList());
            return Task.FromResult<VocabGeneratedQuestion?>(question);
        }
    }
}
