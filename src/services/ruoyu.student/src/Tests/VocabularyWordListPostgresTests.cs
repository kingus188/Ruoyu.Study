using System.Text.Json;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;
using static Ruoyu.Study.Student.Domain.Tests.OverviewTestSupport;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyWordListPostgresTests
{
    private static VocabularyWordListService Service(StudentDbContext context) =>
        new(new VocabularyWordListRepository(context), Memory(), new Clock());

    private static MemoryCardEntity Card(Guid student, string word, string meaning, double stability, DateTimeOffset due) => new()
    { StudentId = student, WordKey = word, MeaningKey = meaning, Stability = stability, Difficulty = 5, State = 2,
        DueAt = due, LastReviewedAt = Now.AddDays(-1), FirstLearnedAt = Now.AddDays(-40), Version = 1, Reps = 6, Lapses = 1 };

    private static VocabIssuedQuestionEntity Question(Guid student, string word, string meaning, string prompt, string answer, DateTimeOffset issued)
    {
        var correct = Guid.NewGuid();
        return new VocabIssuedQuestionEntity { Id = Guid.NewGuid(), StudentId = student, WordKey = word, MeaningKey = meaning,
            WordId = "private-word", MeaningId = "private-meaning", BookId = "book", Kind = 2, Direction = 1, Prompt = prompt,
            CorrectOptionId = correct, OptionsSnapshot = JsonSerializer.Serialize(new[] { new { optionId = correct, text = answer } }),
            IssuedAt = issued, ExpiresAt = issued.AddMinutes(30) };
    }

    [Fact]
    public async Task ReadsOnlyThisStudentsCardsWithLatestSnapshotTextAndWritesNothing()
    {
        await using var fixture = await ErrorProneDatabase.CreateAsync();
        var other = Guid.NewGuid();
        await fixture.ExecuteAsync($"INSERT INTO student_profile(id,name,grade,created_at,updated_at) VALUES ('{other}','other',3,now(),now())");
        await using (var seed = fixture.Context())
        {
            seed.MemoryCards.AddRange(
                Card(fixture.StudentId, "light", "lamp", 30, Now.AddDays(5)),
                Card(fixture.StudentId, "light", "heavy", 2, Now.AddDays(-1)),
                Card(fixture.StudentId, "apple", "fruit", 3, Now.AddDays(1)),
                Card(other, "secret", "m", 30, Now.AddDays(-1)));
            seed.VocabIssuedQuestions.AddRange(
                Question(fixture.StudentId, "light", "lamp", "light", "n. old", Now.AddDays(-9)),
                Question(fixture.StudentId, "light", "lamp", "light", "n. 灯", Now.AddDays(-2)),
                Question(fixture.StudentId, "light", "heavy", "light", "adj. 轻的", Now.AddDays(-2)),
                Question(fixture.StudentId, "light", "lamp", "light", "future", Now.AddDays(1)));
            await seed.SaveChangesAsync();
        }
        var before = await fixture.FingerprintAsync();
        await using var context = fixture.Context();
        var mastered = await Service(context).GetAsync(fixture.StudentId, VocabularyWordList.MasteredView, null);
        Assert.NotNull(mastered);
        Assert.Equal(new VocabularyWordList.CountsDto(1, 1), mastered.Counts);
        var light = Assert.Single(mastered.Items);
        Assert.Equal("light", light.Word);
        Assert.Equal(new[] { "n. 灯", "adj. 轻的" }, light.Meanings.Select(meaning => meaning.Meaning));
        Assert.Equal((6, 1), (light.Meanings[0].Reps, light.Meanings[0].Lapses));
        var due = await Service(context).GetAsync(fixture.StudentId, VocabularyWordList.DueView, null);
        Assert.NotNull(due);
        Assert.Equal("heavy", Assert.Single(Assert.Single(due.Items).Meanings).MeaningKey);
        Assert.Null(await Service(context).GetAsync(Guid.NewGuid(), VocabularyWordList.DueView, null));
        Assert.Equal(before, await fixture.FingerprintAsync());
    }
}
