using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyFillLettersIssuanceTests
{
    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public async Task LegacyFalseConfigurationCannotDisableAnyReviewType(bool free, int pick)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await SeedAsync(fixture, free);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["VocabularyLearning:FillLettersEnabled"] = "false",
            ["VocabularyLearning:FillLettersSlowAnswerMs"] = "16000",
        }).Build();
        configuration.GetSection(VocabularyLearningOptions.SectionName).Bind(fixture.LearningOptions);
        Assert.Equal(16000, fixture.LearningOptions.FillLettersSlowAnswerMs);
        var draws = 0;
        fixture.PickIndex = count => { if (draws++ == 0) { Assert.Equal(3, count); return pick; } return 0; };
        await fixture.StartHttpAsync();
        var data = await NextAsync(fixture, free);
        Assert.Equal(((VocabQuestionDirection)(pick + 1)).ToString(), data.GetProperty("direction").GetString());
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public async Task DefaultPickerReachesAllThreeTypesAndPersistsOnlyTheChosenContract(bool free, int pick)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = await SeedAsync(fixture, free);
        var draws = 0;
        fixture.PickIndex = count => { if (draws++ == 0) { Assert.Equal(3, count); return pick; } return 0; };
        await fixture.StartHttpAsync();
        var data = await NextAsync(fixture, free);
        Assert.Equal(((VocabQuestionDirection)(pick + 1)).ToString(), data.GetProperty("direction").GetString());
        var target = Assert.Single(fixture.Targets);
        Assert.Equal(new[] { "bookId", "chineseToEnglish", "meaningId", "sameEntryKind", "unitId", "wordId" }, target.EnumerateObject().Select(x => x.Name).Order());
        Assert.Equal(JsonValueKind.Null, target.GetProperty("unitId").ValueKind);
        Assert.True(target.GetProperty("sameEntryKind").GetBoolean());
        Assert.Equal(pick != 0, target.GetProperty("chineseToEnglish").GetBoolean());
        Assert.Equal("book-A", target.GetProperty("bookId").GetString());
        Assert.Equal("word-A", target.GetProperty("wordId").GetString());
        Assert.Equal("meaning-A", target.GetProperty("meaningId").GetString());
        await using var context = fixture.Context();
        var saved = (await new VocabIssuedQuestionRepository(context).FindByIdAsync(data.GetProperty("id").GetGuid()))!;
        Assert.Equal(plan, saved.PlanId);
        Assert.Equal(free ? "0" : "1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_plan_day"));
        if (pick != 2) { Assert.Equal(4, data.GetProperty("options").GetArrayLength()); Assert.Null(saved.AnswerWord); Assert.Null(saved.LetterPattern); return; }
        Assert.Equal("explode", saved.AnswerWord);
        Assert.Equal("中文释义", saved.Prompt);
        Assert.Null(saved.CorrectOptionId);
        Assert.Empty(saved.Options);
        Assert.Equal(new[] { "direction", "expiresAt", "id", "kind", "pattern", "prompt" }, data.EnumerateObject().Select(x => x.Name).Order());
        Assert.Equal("e", saved.LetterPattern![0]);
        Assert.Equal(3, saved.LetterPattern.Count(value => value is null));
        Assert.Equal(saved.LetterPattern, data.GetProperty("pattern").EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Null ? null : x.GetString()));
        Assert.Equal("1", await fixture.ScalarAsync($"SELECT count(*) FROM vocab_issued_question WHERE id='{saved.Id}' AND options_snapshot IS NULL"));
    }

    [Theory]
    [InlineData("go", 0)]
    [InlineData("go", 1)]
    [InlineData("I", 0)]
    [InlineData("I", 1)]
    [InlineData("a-b c", 0)]
    [InlineData("a-b c", 1)]
    public async Task IneligibleCardKeysUseTwoTypes(string word, int pick)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await SeedAsync(fixture, true, word);
        fixture.PickIndex = count => { Assert.Equal(2, count); return pick; };
        await fixture.StartHttpAsync();
        var data = await NextAsync(fixture, true);
        Assert.Equal(((VocabQuestionDirection)(pick + 1)).ToString(), data.GetProperty("direction").GetString());
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    public async Task IneligibleCatalogAnswerRedrawsBothDirectionsWithAtMostOneExtraFetch(bool free, int fallback)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await SeedAsync(fixture, free);
        fixture.CatalogCorrectWord = "go";
        Queue<int> draws = new([2, fallback]);
        Queue<int> sizes = new([3, 2]);
        fixture.PickIndex = count => { Assert.Equal(sizes.Dequeue(), count); return draws.Dequeue(); };
        await fixture.StartHttpAsync();
        var data = await NextAsync(fixture, free);
        Assert.Equal(((VocabQuestionDirection)(fallback + 1)).ToString(), data.GetProperty("direction").GetString());
        Assert.Equal(fallback == 0 ? "word-A" : "中文释义", data.GetProperty("prompt").GetString());
        Assert.Empty(draws);
        var targets = fixture.Targets.ToArray();
        Assert.Equal(fallback == 0 ? 2 : 1, targets.Length);
        Assert.True(targets[0].GetProperty("chineseToEnglish").GetBoolean());
        if (fallback == 0)
        {
            Assert.False(targets[1].GetProperty("chineseToEnglish").GetBoolean());
            foreach (var field in new[] { "bookId", "wordId", "meaningId", "sameEntryKind" })
                Assert.Equal(targets[0].GetProperty(field).GetRawText(), targets[1].GetProperty(field).GetRawText());
        }
        Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM vocab_issued_question WHERE direction=3"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PendingQuestionReusesTheSavedPatternWithoutAnotherDrawAndJudgesIt(bool free)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await SeedAsync(fixture, free, "𐐀𐐁𐐂abcd");
        fixture.CatalogCorrectWord = "𐐀𐐁𐐂abcd";
        fixture.PickIndex = count => count == 3 ? 2 : 0;
        await fixture.StartHttpAsync();
        var first = await NextAsync(fixture, free);
        var before = await fixture.FingerprintAsync();
        fixture.PickIndex = _ => throw new InvalidOperationException("Pending reuse must not draw again.");
        var second = await NextAsync(fixture, free);
        foreach (var field in new[] { "id", "kind", "direction", "prompt", "pattern" })
            Assert.Equal(first.GetProperty(field).GetRawText(), second.GetProperty(field).GetRawText());
        Assert.Equal(first.GetProperty("expiresAt").GetDateTimeOffset().ToUnixTimeMilliseconds(), second.GetProperty("expiresAt").GetDateTimeOffset().ToUnixTimeMilliseconds());
        Assert.Equal(before, await fixture.FingerprintAsync());
        Assert.Single(fixture.Targets);
        await using var context = fixture.Context();
        var saved = (await new VocabIssuedQuestionRepository(context).FindByIdAsync(first.GetProperty("id").GetGuid()))!;
        var letters = saved.AnswerWord!.EnumerateRunes().Where((_, index) => saved.LetterPattern![index] is null)
            .Select(rune => Rune.ToLowerInvariant(rune).ToString()).ToArray();
        using var response = await fixture.Client.PostAsJsonAsync($"/api/vocabulary/questions/{saved.Id}/answer", new
        {
            studentId = fixture.StudentId, letters, elapsedMs = 100, localDate = "2026-10-11", tzOffsetMinutes = 480,
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal("Correct", result.GetProperty("result").GetString());
        Assert.Equal(saved.AnswerWord, result.GetProperty("correctWord").GetString());
        Assert.Equal(free ? "0" : "1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_plan_day"));
    }

    [Theory]
    [InlineData(false, false, "failure")]
    [InlineData(false, false, "timeout")]
    [InlineData(false, false, "cancel")]
    [InlineData(true, false, "failure")]
    [InlineData(true, false, "timeout")]
    [InlineData(true, false, "cancel")]
    [InlineData(false, true, "failure")]
    [InlineData(false, true, "timeout")]
    [InlineData(false, true, "cancel")]
    [InlineData(true, true, "failure")]
    [InlineData(true, true, "timeout")]
    [InlineData(true, true, "cancel")]
    public async Task CatalogFailuresAndCancellationInEitherFetchWriteNothing(bool free, bool secondFetch, string outcome)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await SeedAsync(fixture, free);
        if (secondFetch) fixture.CatalogCorrectWord = "go";
        Queue<int> draws = new([2, 0]);
        fixture.PickIndex = _ => draws.Dequeue();
        if (outcome == "failure")
        {
            if (secondFetch) fixture.CatalogStatusAfterFirst = 503; else fixture.CatalogStatus = 503;
        }
        else if (secondFetch) fixture.CatalogDelayAfterFirst = TimeSpan.FromSeconds(2);
        else fixture.CatalogDelay = TimeSpan.FromSeconds(2);
        await fixture.StartHttpAsync();
        var before = await fixture.FingerprintAsync();
        if (outcome == "cancel")
        {
            await using var context = fixture.Context();
            using var cancellation = new CancellationTokenSource();
            var service = fixture.Service(context);
            var pending = free
                ? service.GetNextFreeReviewAsync(fixture.StudentId, cancellation.Token)
                : service.GetNextAsync(fixture.StudentId, VocabQuestionMode.Review, FreeReviewFixture.Day, cancellation.Token);
            var deadline = DateTimeOffset.UtcNow.AddSeconds(5);
            while (fixture.Targets.Count < (secondFetch ? 2 : 1) && DateTimeOffset.UtcNow < deadline)
                await Task.Delay(5);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        }
        else
        {
            using var response = await fixture.Client.PostAsJsonAsync(NextPath(fixture, free), free ? (object)new { } : new { mode = "review" });
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Equal("VOCAB_CATALOG_UNAVAILABLE", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }
        Assert.Equal(secondFetch ? 2 : 1, fixture.Targets.Count);
        Assert.Equal(before, await fixture.FingerprintAsync());
    }

    [Fact]
    public async Task MissingCorrectOptionUsesCatalogFailureAndWritesNothing()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await SeedAsync(fixture, true);
        fixture.PickIndex = _ => 2;
        fixture.MissingCorrectOption = true;
        await fixture.StartHttpAsync();
        var before = await fixture.FingerprintAsync();
        using var response = await fixture.Client.PostAsJsonAsync(NextPath(fixture, true), new { });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(before, await fixture.FingerprintAsync());
    }

    private static async Task<Guid?> SeedAsync(FreeReviewFixture fixture, bool free, string word = "explode")
    {
        var plan = free ? (Guid?)null : await fixture.PlanAsync(VocabPlanStatus.Active);
        await fixture.CardAsync(word, "meaning", plan);
        await fixture.QuestionAsync(plan, word: word, meaning: "meaning");
        fixture.CatalogCorrectWord = "explode";
        fixture.CatalogPrompt = "中文释义";
        return plan;
    }

    private static string NextPath(FreeReviewFixture fixture, bool free) => free ? fixture.Next()
        : $"/api/vocabulary/students/{fixture.StudentId}/questions/next?localDate=2026-10-11&tzOffsetMinutes=480";

    private static async Task<JsonElement> NextAsync(FreeReviewFixture fixture, bool free)
    {
        using var response = await fixture.Client.PostAsJsonAsync(NextPath(fixture, free), free ? (object)new { } : new { mode = "review" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("question");
    }
}
