using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyFillLettersPostgresTests
{
    [Theory]
    [InlineData(VocabQuestionDirection.EnglishToChinese)]
    [InlineData(VocabQuestionDirection.ChineseToEnglish)]
    [InlineData(VocabQuestionDirection.FillLetters)]
    public async Task AllRepositoryReadersRoundTripBothShapesWithoutChangingOriginalText(VocabQuestionDirection direction)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = await fixture.PlanAsync(VocabPlanStatus.Active);
        var now = DateTimeOffset.UtcNow;
        var fill = direction == VocabQuestionDirection.FillLetters;
        var option = Guid.NewGuid();
        var question = new VocabIssuedQuestionModel
        {
            Id = Guid.NewGuid(), StudentId = fixture.StudentId, PlanId = plan, Kind = VocabQuestionKind.New,
            WordKey = "exact-word", MeaningKey = "exact-meaning", WordId = "private-word", MeaningId = "private-meaning", BookId = "book",
            Direction = direction, Prompt = "prompt", Options = fill ? [] : [new(option, "Original option")],
            CorrectOptionId = fill ? null : option, LetterPattern = fill ? ["𐐀", null, "-", "b", null, "'", " "] : null,
            AnswerWord = fill ? "𐐀A-bC' " : null, IssuedAt = now, ExpiresAt = now.AddMinutes(30),
        };
        await using (var context = fixture.Context())
        {
            await new VocabIssuedQuestionRepository(context).AddRangeAsync([question]);
            await context.SaveChangesAsync();
        }
        await using (var context = fixture.Context())
        {
            var repository = new VocabIssuedQuestionRepository(context);
            Check(question, await repository.FindByIdAsync(question.Id));
            Check(question, await repository.FindPendingByKindAsync(fixture.StudentId, VocabQuestionKind.New, false, now));
            Check(question, await repository.FindLatestByCardKeyAsync(fixture.StudentId, question.WordKey, question.MeaningKey));
            Assert.Contains(question.WordKey, await repository.FindPendingNewWordKeysAsync(fixture.StudentId, [question.WordKey], now));
            Assert.Empty(await repository.FindPendingNewWordKeysAsync(fixture.StudentId, [question.WordKey], now, plan));
            Assert.Contains(question.WordKey, await repository.FindPendingNewWordKeysAsync(fixture.StudentId, [question.WordKey], now, Guid.NewGuid()));
            Assert.True(await repository.HasPendingForWordAsync(fixture.StudentId, question.WordKey, now));
            await repository.MarkAnsweredAsync(question.Id, now);
            await new VocabAttemptRepository(context).AddAsync(new VocabAttemptModel
            {
                IssuedQuestionId = question.Id, Result = VocabAttemptResult.Wrong, SelectedOptionId = fill ? null : option,
                FilledLetters = fill ? ["a", "C"] : null, ElapsedMs = 123, Rating = ReviewRating.Again, AnsweredAt = now, LocalDate = FreeReviewFixture.Day,
            });
            await context.SaveChangesAsync();
        }
        await using (var context = fixture.Context())
        {
            var attempt = await new VocabAttemptRepository(context).FindByQuestionIdAsync(question.Id);
            Assert.NotNull(attempt); Assert.Equal(VocabAttemptResult.Wrong, attempt.Result);
            Assert.Equal(fill ? null : (Guid?)option, attempt.SelectedOptionId);
            Assert.Equal(fill ? ["a", "C"] : (string[]?)null, attempt.FilledLetters);
            var stored = await context.VocabIssuedQuestions.SingleAsync();
            Assert.Equal(fill, stored.OptionsSnapshot is null); Assert.Equal(question.CorrectOptionId, stored.CorrectOptionId);
            Assert.NotNull(stored.AnsweredAt);
        }
        // Free pending-review and card-location readers use the same nullable mapper.
        await using (var context = fixture.Context())
        {
            question.Id = Guid.NewGuid(); question.PlanId = null; question.Kind = VocabQuestionKind.Review;
            await new VocabIssuedQuestionRepository(context).AddRangeAsync([question]); await context.SaveChangesAsync();
        }
        await using (var context = fixture.Context())
        {
            var repository = new VocabIssuedQuestionRepository(context);
            Check(question, await repository.FindPendingByKindAsync(fixture.StudentId, VocabQuestionKind.Review, true, now));
            Assert.Contains(new CardKey(question.WordKey, question.MeaningKey), await repository.FindPendingReviewCardKeysAsync(fixture.StudentId, now));
        }
    }

    private static void Check(VocabIssuedQuestionModel expected, VocabIssuedQuestionModel? actual)
    {
        Assert.NotNull(actual); Assert.Equal(expected.Id, actual.Id); Assert.Equal(expected.Direction, actual.Direction);
        Assert.Equal(expected.Options, actual.Options); Assert.Equal(expected.CorrectOptionId, actual.CorrectOptionId);
        Assert.Equal(expected.LetterPattern, actual.LetterPattern); Assert.Equal(expected.AnswerWord, actual.AnswerWord);
    }
}
