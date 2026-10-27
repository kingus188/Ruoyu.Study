using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed partial class VocabularyLearningServiceTests
{
    [Fact]
    public async Task ExtraBatchesStopAtTwentyAndOnlyANewRequestStartsAnotherBatch()
    {
        var plan = await CreatePlanWithWordsAsync(65, 20);
        for (var i = 0; i < 20; i++) await AnswerCorrectAsync(await LearnOneNewWordAsync(plan));
        var checkedIn = (await _service.GetTodayAsync(plan.StudentId, Day)).CompletedAt;
        var seen = new HashSet<string>();
        foreach (var count in new[] { 20, 20, 5 })
        {
            var id = Guid.NewGuid();
            for (var i = 0; i < count; i++)
            {
                _dbContext.ChangeTracker.Clear();
                var service = CreateService();
                var next = await service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day, extraBatchId: id);
                Assert.NotNull(next.Question);
                Assert.True(seen.Add(next.Question!.WordKey));
                Assert.Equal(20, next.ExtraBatch!.Target);
                Assert.Equal(count, next.ExtraBatch.Required);
                Assert.Equal(i, next.ExtraBatch.Completed);
                await AnswerWrongAsync(next.Question);
            }
            for (var retry = 0; retry < 2; retry++)
            {
                var done = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day, extraBatchId: id);
                Assert.Null(done.Question);
                Assert.Equal("extra-batch-completed", done.DoneReason);
                Assert.Equal(count, done.ExtraBatch!.Completed);
                Assert.NotNull(done.ExtraBatch.CompletedAt);
            }
            Assert.Null((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day)).Question);
        }
        Assert.Equal(45, seen.Count);
        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(65, today.NewWordsLearned);
        Assert.Equal(checkedIn, today.CompletedAt);
        Assert.True(today.NewWordsExhausted);
        Assert.Equal("scope-exhausted", (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day, extraBatchId: Guid.NewGuid())).DoneReason);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FrozenGroupsSkipOtherPlansPendingWordsBeforeTakingTheDailyLimit(bool extra)
    {
        var plan = await CreatePlanWithWordsAsync(7, 2);
        if (extra)
            for (var i = 0; i < 2; i++) await AnswerCorrectAsync(await LearnOneNewWordAsync(plan));
        var oldPlan = new VocabPlanModel
        {
            Id = Guid.NewGuid(), StudentId = plan.StudentId, BookId = plan.BookId, DailyNewWords = 2,
            Controller = VocabPlanController.Student, Status = VocabPlanStatus.Ended,
            StartDate = Day.AddDays(-1), TotalWords = 7, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
        };
        await new VocabPlanRepository(_dbContext).AddAsync(oldPlan);
        await _dbContext.SaveChangesAsync();
        var held = extra ? "w3" : "w1";
        SeedQuestion(oldPlan, held, $"mk-{held}-m1", $"wid-{held}-m1", $"mid-{held}-m1", DateTimeOffset.UtcNow);
        var batchId = Guid.NewGuid();
        var mode = extra ? VocabQuestionMode.Extra : VocabQuestionMode.New;
        for (var i = 0; i < 2; i++)
        {
            var next = await _service.GetNextAsync(plan.StudentId, mode, Day, extraBatchId: extra ? batchId : null);
            Assert.NotNull(next.Question);
            Assert.Equal($"w{(extra ? 4 : 2) + i}", next.Question!.WordKey);
            await AnswerCorrectAsync(next.Question);
        }
        var done = await _service.GetNextAsync(plan.StudentId, mode, Day, extraBatchId: extra ? batchId : null);
        Assert.Null(done.Question);
        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.NotNull(today.CompletedAt);
        Assert.False(today.NewWordsExhausted);
        if (extra)
        {
            Assert.Equal(2, done.ExtraBatch!.Required);
            Assert.Equal(2, done.ExtraBatch.Completed);
        }
        else Assert.Equal(2, today.NewWordsLearned);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExtraResumesCurrentPlanPendingWordsAndTemporaryHoldsDoNotExhaustScope(bool otherPlan)
    {
        var plan = await CreatePlanWithWordsAsync(3, 2);
        for (var i = 0; i < 2; i++) await AnswerCorrectAsync(await LearnOneNewWordAsync(plan));
        var pending = SeedQuestion(plan, "w3", "mk-w3-m1", "wid-w3-m1", "mid-w3-m1", DateTimeOffset.UtcNow);
        if (otherPlan)
        {
            var entity = await _dbContext.VocabIssuedQuestions.SingleAsync(question => question.Id == pending.Id);
            entity.PlanId = Guid.NewGuid();
            await _dbContext.SaveChangesAsync();
        }
        var next = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day, extraBatchId: Guid.NewGuid());
        if (otherPlan)
        {
            Assert.Null(next.Question);
            Assert.Equal(0, next.ExtraBatch!.Required);
            Assert.NotNull(next.ExtraBatch.CompletedAt);
            Assert.False((await _service.GetTodayAsync(plan.StudentId, Day)).NewWordsExhausted);
        }
        else
        {
            Assert.Equal(pending.Id, next.Question!.Id);
            Assert.Equal(1, next.ExtraBatch!.Required);
            await AnswerCorrectAsync(next.Question);
            Assert.NotNull((await _service.GetTodayAsync(plan.StudentId, Day)).ExtraBatch!.CompletedAt);
        }
    }

    [Fact]
    public async Task ResumeAliasesAndSizeSnapshotsSurviveConfigurationChanges()
    {
        var plan = await CreatePlanWithWordsAsync(12, 2);
        for (var i = 0; i < 2; i++) await AnswerCorrectAsync(await LearnOneNewWordAsync(plan));
        var id = Guid.NewGuid();
        var first = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day, extraBatchId: id);
        await AnswerCorrectAsync(first.Question!);
        var pending = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day, extraBatchId: id);
        var otherDevice = Guid.NewGuid();
        var resumed = await CreateService().GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day, extraBatchId: otherDevice);
        Assert.Equal(pending.Question!.Id, resumed.Question!.Id);
        Assert.Equal(id, resumed.ExtraBatch!.Id);
        await _planService.UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), plan.Version, null, 3);
        Assert.Equal(2, (await _service.GetTodayAsync(plan.StudentId, Day)).ExtraBatch!.Target);
        await AnswerCorrectAsync(resumed.Question);
        Assert.Equal("extra-batch-completed", (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day, extraBatchId: otherDevice)).DoneReason);
        var next = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day, extraBatchId: Guid.NewGuid());
        Assert.Equal(3, next.ExtraBatch!.Target);
        Assert.Equal(3, next.ExtraBatch.Required);
        Assert.Equal(2, (await _service.GetTodayAsync(plan.StudentId, Day)).NewWordsTarget);
        Assert.Equal(3, (await _service.GetTodayAsync(plan.StudentId, Day)).ExtraBatchSize);
    }

    [Fact]
    public async Task ExtraCountsAWordAfterAllMeaningsAndDoesNotReopenCheckIn()
    {
        _scopeReader.Entries = [Entry("first", "m1"), Entry("second", "m1"), Entry("second", "m2"), Entry("third", "m1")];
        var plan = await CreatePlanAsync(1);
        await AnswerCorrectAsync(await LearnOneNewWordAsync(plan));
        var checkIn = (await _service.GetTodayAsync(plan.StudentId, Day)).CompletedAt;
        var id = Guid.NewGuid();
        await AnswerCorrectAsync((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day, extraBatchId: id)).Question!);
        Assert.Equal(0, (await _service.GetTodayAsync(plan.StudentId, Day)).ExtraBatch!.Completed);
        await AnswerCorrectAsync((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day, extraBatchId: id)).Question!);
        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(1, today.ExtraBatch!.Completed);
        Assert.NotNull(today.ExtraBatch.CompletedAt);
        Assert.Equal(checkIn, today.CompletedAt);
        Assert.Null((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day, extraBatchId: id)).Question);
    }

    [Fact]
    public async Task LaterDailyLearningCanFinishAnEarlierExtraBatchWithoutLosingEitherDaysProgress()
    {
        var plan = await CreatePlanWithWordsAsync(10, 2);
        for (var i = 0; i < 2; i++) await AnswerCorrectAsync(await LearnOneNewWordAsync(plan));
        var id = Guid.NewGuid();
        await AnswerCorrectAsync((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day, extraBatchId: id)).Question!);
        var oldPending = (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day, extraBatchId: id)).Question!;
        var tomorrow = Day.AddDays(1);
        var next = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, tomorrow);
        Assert.Equal(oldPending.Id, next.Question!.Id);
        await AnswerCorrectAsync(next.Question, tomorrow);
        await AnswerCorrectAsync((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, tomorrow)).Question!, tomorrow);
        var current = await _service.GetTodayAsync(plan.StudentId, tomorrow);
        Assert.Equal(2, current.NewWordsLearned);
        while ((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, tomorrow)).Question is { } review)
            await AnswerCorrectAsync(review, tomorrow);
        Assert.NotNull((await _service.GetTodayAsync(plan.StudentId, tomorrow)).CompletedAt);
        var prior = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(3, prior.NewWordsLearned);
        Assert.Equal(2, prior.ExtraBatch!.Completed);
        Assert.NotNull(prior.ExtraBatch.CompletedAt);
        Assert.Equal("extra-batch-completed", (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, tomorrow, extraBatchId: id)).DoneReason);
    }

    [Fact]
    public async Task HistoricalPlansCardsAndCheckInsArePreservedAndNotCountedAsTodaysWork()
    {
        var plan = await CreatePlanWithWordsAsync(6, 2);
        var historyPlan = new VocabPlanModel
        {
            Id = Guid.NewGuid(), StudentId = plan.StudentId, BookId = "historical-book", DailyNewWords = 2,
            Controller = VocabPlanController.Student, Status = VocabPlanStatus.Ended,
            StartDate = Day.AddDays(-40), TotalWords = 3, CreatedAt = DateTimeOffset.UtcNow.AddDays(-40), UpdatedAt = DateTimeOffset.UtcNow.AddDays(-20),
        };
        await new VocabPlanRepository(_dbContext).AddAsync(historyPlan);
        var completedAt = DateTimeOffset.UtcNow.AddDays(-30);
        await new VocabPlanDayRepository(_dbContext).AddAsync(new VocabPlanDayModel
        {
            PlanId = historyPlan.Id, LocalDate = Day.AddDays(-30), NewWordsTarget = 3, NewWordsLearned = 3,
            CompletedAt = completedAt, CreatedAt = completedAt, UpdatedAt = completedAt,
        });
        await _dbContext.SaveChangesAsync();
        for (var i = 1; i <= 3; i++)
        {
            await _memoryService.RecordAsync(plan.StudentId, $"w{i}", $"mk-w{i}-m1", ReviewRating.Good, DateTimeOffset.UtcNow.AddDays(-30), historyPlan.Id);
            await SeedQuestionHistoryAsync(plan, $"w{i}", $"mk-w{i}-m1", $"wid-w{i}-m1", $"mid-w{i}-m1");
        }
        var initial = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(0, initial.NewWordsLearned);
        Assert.Equal(0, initial.ReviewCompleted);
        Assert.Equal(2, initial.ReviewRequired);
        for (var i = 0; i < 2; i++)
        {
            var question = await LearnOneNewWordAsync(plan);
            Assert.Equal($"w{i + 4}", question.WordKey);
            await AnswerCorrectAsync(question);
        }
        for (var i = 0; i < 2; i++) await AnswerCorrectAsync((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, Day)).Question!);
        var extra = await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day, extraBatchId: Guid.NewGuid());
        Assert.Equal("w6", extra.Question!.WordKey);
        Assert.Equal(1, extra.ExtraBatch!.Required);
        await AnswerCorrectAsync(extra.Question);
        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(3, today.NewWordsLearned);
        Assert.Equal(6, await _dbContext.MemoryCards.CountAsync());
        var card = await new MemoryCardRepository(_dbContext).FindAsync(plan.StudentId, "w1", "mk-w1-m1");
        Assert.Equal(historyPlan.Id, card!.FirstLearnedPlanId);
        var history = (await new VocabPlanDayRepository(_dbContext).FindAsync(historyPlan.Id, Day.AddDays(-30)))!;
        Assert.Equal(completedAt, history.CompletedAt);
        Assert.Equal(3, history.NewWordsLearned);
        Assert.Null(history.Tasks);
    }
}
