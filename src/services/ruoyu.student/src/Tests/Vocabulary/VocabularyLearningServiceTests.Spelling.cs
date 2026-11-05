using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// When reviews may ask for spelling: only graduated cards get review mode, and a word is never
/// reviewed on the same day it is being learned as new.
/// </summary>
public sealed partial class VocabularyLearningServiceTests
{
    [Fact]
    public async Task ReviewsAskForChoiceOnlyUntilTheCardGraduates()
    {
        _scopeReader.Entries = [Entry("learning", "m1"), Entry("graduated", "m1")];
        var plan = await CreatePlanAsync(2);
        await _memoryService.RecordAsync(plan.StudentId, "learning", "mk-learning-m1", ReviewRating.Again,
            DateTimeOffset.UtcNow.AddDays(-2), plan.Id);
        await AddGraduatedCardAsync(plan, "graduated", "mk-graduated-m1");
        await SeedQuestionHistoryAsync(plan, "learning", "mk-learning-m1", "wid-learning-m1", "mid-learning-m1");
        await SeedQuestionHistoryAsync(plan, "graduated", "mk-graduated-m1", "wid-graduated-m1", "mid-graduated-m1");
        _generator.ReviewDirection = VocabQuestionDirection.FillLetters;

        var directions = new Dictionary<string, VocabQuestionDirection>();
        while ((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, Day)).Question is { } question)
        {
            Assert.Equal(VocabQuestionKind.Review, question.Kind);
            directions.Add(question.WordKey, question.Direction);
            await _service.AnswerAsync(question.Id, plan.StudentId, null, true, 100, Day);
        }

        Assert.Equal(VocabQuestionDirection.EnglishToChinese, directions["learning"]);
        Assert.Equal(VocabQuestionDirection.FillLetters, directions["graduated"]);
        Assert.Equal(VocabGenerationMode.New, Assert.Single(_generator.Requests, request => request.WordId == "wid-learning-m1").Mode);
        Assert.Equal(VocabGenerationMode.Review, Assert.Single(_generator.Requests, request => request.WordId == "wid-graduated-m1").Mode);
    }

    [Fact]
    public async Task LearningCardWithoutAChoiceQuestionIsStillReviewedInReviewMode()
    {
        _scopeReader.Entries = [Entry("tiny", "m1")];
        var plan = await CreatePlanAsync(1);
        await _memoryService.RecordAsync(plan.StudentId, "tiny", "mk-tiny-m1", ReviewRating.Again,
            DateTimeOffset.UtcNow.AddDays(-2), plan.Id);
        await SeedQuestionHistoryAsync(plan, "tiny", "mk-tiny-m1", "wid-tiny-m1", "mid-tiny-m1");
        _generator.FailNewModeForWordIds.Add("wid-tiny-m1");
        _generator.ReviewDirection = VocabQuestionDirection.FillLetters;

        var question = (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, Day)).Question!;

        Assert.Equal((VocabQuestionKind.Review, VocabQuestionDirection.FillLetters), (question.Kind, question.Direction));
        Assert.Equal([VocabGenerationMode.New, VocabGenerationMode.Review], _generator.Requests.Select(request => request.Mode));
    }

    [Fact]
    public async Task WordWithAnOpenNewQuestionIsNotReviewedThatDay()
    {
        _scopeReader.Entries = [Entry("alpha", "m1"), Entry("word", "m1"), Entry("word", "m2")];
        var plan = await CreatePlanAsync(1);
        await _memoryService.RecordAsync(plan.StudentId, "word", "mk-word-m1", ReviewRating.Again,
            DateTimeOffset.UtcNow.AddDays(-2), plan.Id);
        await SeedQuestionHistoryAsync(plan, "word", "mk-word-m1", "wid-word-m1", "mid-word-m1");
        // The other meaning is still open as a new-word question from another plan.
        var open = SeedQuestion(plan, "word", "mk-word-m2", "wid-word-m2", "mid-word-m2", DateTimeOffset.UtcNow);
        var entity = await _dbContext.VocabIssuedQuestions.SingleAsync(question => question.Id == open.Id);
        entity.PlanId = Guid.NewGuid();
        await _dbContext.SaveChangesAsync();

        var today = await _service.GetTodayAsync(plan.StudentId, Day);

        Assert.Equal((0, 0), (today.ReviewRequired, today.FillReviewRequired));
        var learned = (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.New, Day)).Question!;
        Assert.Equal(("alpha", VocabQuestionKind.New), (learned.WordKey, learned.Kind));
        await AnswerCorrectAsync(learned);
        Assert.Null((await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, Day)).Question);
        Assert.DoesNotContain(_generator.Requests, request => request.WordId == "wid-word-m1");
    }

    [Fact]
    public async Task ExtraBatchSkipsWordsReviewedToday()
    {
        _scopeReader.Entries = [Entry("alpha", "m1"), Entry("word", "m1"), Entry("word", "m2"), Entry("beta", "m1")];
        var plan = await CreatePlanAsync(1);
        await _memoryService.RecordAsync(plan.StudentId, "word", "mk-word-m1", ReviewRating.Again,
            DateTimeOffset.UtcNow.AddDays(-2), plan.Id);
        await SeedQuestionHistoryAsync(plan, "word", "mk-word-m1", "wid-word-m1", "mid-word-m1");
        await AnswerCorrectAsync(await LearnOneNewWordAsync(plan));
        var review = (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Review, Day)).Question!;
        Assert.Equal("word", review.WordKey);
        await AnswerCorrectAsync(review);
        Assert.NotNull((await _service.GetTodayAsync(plan.StudentId, Day)).CompletedAt);

        var extra = (await _service.GetNextAsync(plan.StudentId, VocabQuestionMode.Extra, Day)).Question!;

        Assert.Equal(("beta", VocabQuestionKind.Extra), (extra.WordKey, extra.Kind));
        Assert.Equal(VocabQuestionDirection.EnglishToChinese, extra.Direction);
    }

    private async Task AddGraduatedCardAsync(VocabPlanModel plan, string wordKey, string meaningKey)
    {
        var now = DateTimeOffset.UtcNow;
        await new MemoryCardRepository(_dbContext).AddAsync(new MemoryCardModel
        {
            StudentId = plan.StudentId, WordKey = wordKey, MeaningKey = meaningKey, State = MemoryCardState.Review,
            Stability = 3, Difficulty = 5, DueAt = now.AddDays(-1), LastReviewedAt = now.AddDays(-4),
            FirstLearnedAt = now.AddDays(-6), FirstLearnedPlanId = plan.Id, Reps = 3,
        });
        await _dbContext.SaveChangesAsync();
    }
}
