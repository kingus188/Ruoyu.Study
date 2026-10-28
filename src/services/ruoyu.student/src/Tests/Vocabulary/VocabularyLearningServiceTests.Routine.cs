using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed partial class VocabularyLearningServiceTests
{
    [Fact]
    public async Task FirstDailyVisitCreatesOneReviewOnlyRoutineAndKeepsHistoricalCheckIns()
    {
        var student = Guid.NewGuid();
        _dbContext.StudentProfiles.Add(new StudentProfileEntity { Id = student, Name = "Routine learner" });
        await _dbContext.SaveChangesAsync();
        var historical = await _planService.CreateAsync(student, VocabPlanActor.AsStudent(), [], 7);
        var completedAt = DateTimeOffset.UtcNow.AddDays(-2);
        await new VocabPlanDayRepository(_dbContext).AddAsync(new VocabPlanDayModel
        {
            PlanId = historical.Id, LocalDate = Day.AddDays(-2), NewWordsTarget = 7,
            NewWordsLearned = 7, CompletedAt = completedAt, CreatedAt = completedAt, UpdatedAt = completedAt,
        });
        await _dbContext.SaveChangesAsync();
        var historicalRow = await _dbContext.VocabPlans.SingleAsync(p => p.Id == historical.Id);
        historicalRow.Status = (int)VocabPlanStatus.Ended;
        await _dbContext.SaveChangesAsync();
        _scopeReader.Unavailable = true;

        var today = await _service.GetTodayAsync(student, Day);
        Assert.Null(today.CompletedAt);
        Assert.Equal(0, today.LearningRequired);
        Assert.Equal(today.PlanId, (await _service.GetTodayAsync(student, Day)).PlanId);
        Assert.Equal(2, await _dbContext.VocabPlans.CountAsync());
        Assert.Empty((await _planService.GetStudentPlanAsync(student))!.Segments);
        Assert.Equal(completedAt, (await new VocabPlanDayRepository(_dbContext).FindAsync(historical.Id, Day.AddDays(-2)))!.CompletedAt);
    }

    [Fact]
    public async Task ReviewOnlyFillsBothGroupsDueFirstThenEarlyCardsWithoutRepeatingWords()
    {
        var plan = await _planService.CreateAsync(Guid.NewGuid(), VocabPlanActor.AsStudent(), [], 2);
        for (var index = 0; index < 5; index++)
        {
            var word = $"old-{index}";
            await _memoryService.RecordAsync(plan.StudentId, word, "meaning", ReviewRating.Good, DateTimeOffset.UtcNow);
            await SeedQuestionHistoryAsync(new VocabPlanModel { Id = plan.Id, StudentId = plan.StudentId, BookId = "historical-book" }, word, "meaning", $"wid-{word}", $"mid-{word}");
            var card = await _dbContext.MemoryCards.SingleAsync(card => card.StudentId == plan.StudentId && card.WordKey == word);
            card.DueAt = DateTimeOffset.UtcNow.AddDays(index - 1);
            await _dbContext.SaveChangesAsync();
        }
        _scopeReader.Unavailable = true;
        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(2, today.LearningRequired);
        Assert.Equal(2, today.ReviewRequired);
        var snapshot = (await new VocabPlanDayRepository(_dbContext).FindAsync(plan.Id, Day))!;
        Assert.Equal(["old-0", "old-1"], snapshot.DueInScope.Select(key => key.WordKey));
        Assert.Equal(["old-2", "old-3"], snapshot.Tasks!.FillReviews.Select(key => key.WordKey));
        foreach (var mode in new[] { VocabQuestionMode.New, VocabQuestionMode.Review })
            while ((await _service.GetNextAsync(plan.StudentId, mode, Day)).Question is { } question)
            {
                Assert.Equal(VocabQuestionKind.Review, question.Kind);
                await AnswerCorrectAsync(question);
            }
        today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.NotNull(today.CompletedAt);
        Assert.Equal(0, today.NewWordsLearned);
        Assert.Equal(5, await _dbContext.MemoryCards.CountAsync());
        Assert.Equal(VocabPlanStatus.Active, (await _planService.GetStudentPlanAsync(plan.StudentId))!.Status);
        var nextDay = await _service.GetTodayAsync(plan.StudentId, Day.AddDays(1));
        Assert.Null(nextDay.CompletedAt);
        Assert.Equal(2, nextDay.LearningRequired);
        Assert.Equal(2, nextDay.ReviewRequired);
        Assert.Equal(today.CompletedAt, (await _service.GetTodayAsync(plan.StudentId, Day)).CompletedAt);
    }

    [Fact]
    public async Task ReviewOnlyWithFewerLearnedWordsUsesActualDistinctCount()
    {
        var plan = await _planService.CreateAsync(Guid.NewGuid(), VocabPlanActor.AsStudent(), [], 20);
        await _memoryService.RecordAsync(plan.StudentId, "old", "meaning", ReviewRating.Good, DateTimeOffset.UtcNow);
        var today = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(0, today.LearningRequired);
        Assert.Equal(1, today.ReviewRequired);
        Assert.Null(today.CompletedAt);
    }

    [Fact]
    public async Task ClearingNewWordScopeKeepsTheRoutineAndFrozenDailyTasks()
    {
        var plan = await CreatePlanWithWordsAsync(3, 2);
        var before = await _service.GetTodayAsync(plan.StudentId, Day);
        var updated = await _planService.UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), plan.Version, [], null);
        Assert.Empty(updated.Segments);
        Assert.Equal(0, updated.TotalWords);
        Assert.Equal(VocabPlanStatus.Active, updated.Status);
        var after = await _service.GetTodayAsync(plan.StudentId, Day);
        Assert.Equal(before.PlanId, after.PlanId);
        Assert.Equal(before.LearningRequired, after.LearningRequired);
        Assert.Equal(2, after.LearningRequired);
    }
}
