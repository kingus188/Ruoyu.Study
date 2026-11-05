using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// Review issuance through Lexarbor's on-demand learning-question route (IKS4TY) with real PostgreSQL and a
/// controlled Lexarbor HTTP fake: one review-mode request per question, the provider's type saved as received,
/// no local type draw or letter hiding, no writes on provider failures or invalid responses, and pre-upgrade
/// questions resumed and judged from their saved snapshots while Lexarbor is unavailable.
/// </summary>
[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyQuestionIssuanceTests
{
    [Theory]
    [InlineData(false, "EnglishToChinese")]
    [InlineData(false, "ChineseToEnglish")]
    [InlineData(false, "FillLetters")]
    [InlineData(true, "EnglishToChinese")]
    [InlineData(true, "ChineseToEnglish")]
    [InlineData(true, "FillLetters")]
    public async Task ReviewSavesTheTypeLexarborChoseFromOneRequest(bool free, string type)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = await SeedAsync(fixture, free);
        fixture.CatalogType = type;
        // Two blanks: not what Student's former 40% rule would produce, so a regenerated pattern would differ.
        fixture.CatalogPattern = ["e", "x", null, "l", "o", null, "e"];
        await fixture.StartHttpAsync();

        var data = await NextAsync(fixture, free);

        Assert.Equal(type, data.GetProperty("direction").GetString());
        var target = Assert.Single(fixture.Targets);
        Assert.Equal(["bookId", "meaningId", "mode", "sameEntryKind", "unitId", "wordId"], target.EnumerateObject().Select(x => x.Name).Order());
        Assert.Equal("review", target.GetProperty("mode").GetString());
        Assert.Equal(JsonValueKind.Null, target.GetProperty("unitId").ValueKind);
        Assert.True(target.GetProperty("sameEntryKind").GetBoolean());
        Assert.Equal("book-A", target.GetProperty("bookId").GetString());
        Assert.Equal("word-A", target.GetProperty("wordId").GetString());
        Assert.Equal("meaning-A", target.GetProperty("meaningId").GetString());

        await using var context = fixture.Context();
        var saved = (await new VocabIssuedQuestionRepository(context).FindByIdAsync(data.GetProperty("id").GetGuid()))!;
        Assert.Equal(plan, saved.PlanId);
        Assert.Equal(VocabQuestionKind.Review, saved.Kind);
        Assert.Equal(Enum.Parse<VocabQuestionDirection>(type), saved.Direction);
        Assert.Equal(("explode", "meaning", "book-A", "word-A", "meaning-A"), (saved.WordKey, saved.MeaningKey, saved.BookId, saved.WordId, saved.MeaningId));
        Assert.Equal(free ? "0" : "1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_plan_day"));
        if (type != "FillLetters")
        {
            Assert.Equal(type == "EnglishToChinese" ? "word-A" : "中文释义", saved.Prompt);
            Assert.Equal(["explode", "option-1", "option-2", "option-3"], saved.Options.Select(option => option.Text));
            Assert.Equal(saved.Options[0].OptionId, saved.CorrectOptionId);
            Assert.Equal(4, saved.Options.Select(option => option.OptionId).Distinct().Count());
            Assert.DoesNotContain(Guid.Empty, saved.Options.Select(option => option.OptionId));
            Assert.Null(saved.AnswerWord);
            Assert.Null(saved.LetterPattern);
            Assert.Equal(saved.Options.Select(option => option.OptionId), data.GetProperty("options").EnumerateArray().Select(x => x.GetProperty("optionId").GetGuid()));
            return;
        }
        Assert.Equal("中文释义", saved.Prompt);
        Assert.Equal("explode", saved.AnswerWord);
        Assert.Null(saved.CorrectOptionId);
        Assert.Empty(saved.Options);
        Assert.Equal(["e", "x", null, "l", "o", null, "e"], saved.LetterPattern!);
        Assert.Equal(["direction", "expiresAt", "id", "kind", "pattern", "prompt"], data.EnumerateObject().Select(x => x.Name).Order());
        Assert.Equal(saved.LetterPattern, data.GetProperty("pattern").EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Null ? null : x.GetString()));
        Assert.DoesNotContain("explode", data.GetRawText(), StringComparison.Ordinal);
        Assert.Equal("1", await fixture.ScalarAsync($"SELECT count(*) FROM vocab_issued_question WHERE id='{saved.Id}' AND options_snapshot IS NULL"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReviewOfACardStillLearningAsksForAChoiceQuestion(bool free)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = free ? (Guid?)null : await fixture.PlanAsync(VocabPlanStatus.Active);
        await fixture.CardAsync("explode", "meaning", plan, state: MemoryCardState.Learning);
        await fixture.QuestionAsync(plan, word: "explode", meaning: "meaning");
        fixture.CatalogCorrectWord = "explode";
        fixture.CatalogPrompt = "中文释义";
        fixture.CatalogType = "EnglishToChinese";
        await fixture.StartHttpAsync();

        var data = await NextAsync(fixture, free);

        Assert.Equal("new", Assert.Single(fixture.Targets).GetProperty("mode").GetString());
        await using var context = fixture.Context();
        var saved = (await new VocabIssuedQuestionRepository(context).FindByIdAsync(data.GetProperty("id").GetGuid()))!;
        Assert.Equal((VocabQuestionKind.Review, VocabQuestionDirection.EnglishToChinese), (saved.Kind, saved.Direction));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NewFillLettersQuestionIsReusedWithoutAnotherRequestAndJudgedFromTheSavedAnswer(bool free)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await SeedAsync(fixture, free, "𐐀𐐁𐐂abcd");
        fixture.CatalogType = "FillLetters";
        fixture.CatalogCorrectWord = "𐐀𐐁𐐂abcd";
        fixture.CatalogPattern = ["𐐀", null, "𐐂", null, "b", null, "d"];
        await fixture.StartHttpAsync();
        var first = await NextAsync(fixture, free);
        var before = await fixture.FingerprintAsync();
        await fixture.StopCatalogAsync();

        var second = await NextAsync(fixture, free);

        foreach (var field in new[] { "id", "kind", "direction", "prompt", "pattern" })
            Assert.Equal(first.GetProperty(field).GetRawText(), second.GetProperty(field).GetRawText());
        Assert.Equal(first.GetProperty("expiresAt").GetDateTimeOffset().ToUnixTimeMilliseconds(), second.GetProperty("expiresAt").GetDateTimeOffset().ToUnixTimeMilliseconds());
        Assert.Equal(before, await fixture.FingerprintAsync());
        Assert.Single(fixture.Targets);
        using var response = await AnswerAsync(fixture, first.GetProperty("id").GetGuid(), new { letters = new[] { "𐐁", "A", "C" } });
        var result = await DataAsync(response);
        Assert.Equal("Correct", result.GetProperty("result").GetString());
        Assert.Equal("𐐀𐐁𐐂abcd", result.GetProperty("correctWord").GetString());
        Assert.Equal(new[] { "𐐁", "A", "C" }, JsonSerializer.Deserialize<string[]>(await fixture.ScalarAsync("SELECT filled_letters FROM vocab_attempt"))!);
        Assert.Single(fixture.Targets);
    }

    [Theory]
    [InlineData(false, "503")]
    [InlineData(false, "429")]
    [InlineData(false, "400")]
    [InlineData(false, "bare-404")]
    [InlineData(false, "422-mismatch")]
    [InlineData(false, "timeout")]
    [InlineData(false, "cancel")]
    [InlineData(true, "503")]
    [InlineData(true, "429")]
    [InlineData(true, "400")]
    [InlineData(true, "bare-404")]
    [InlineData(true, "422-mismatch")]
    [InlineData(true, "timeout")]
    [InlineData(true, "cancel")]
    public async Task ProviderFailuresAndCancellationWriteNothingAndPruneNothing(bool free, string outcome)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await SeedAsync(fixture, free);
        switch (outcome)
        {
            case "503": fixture.CatalogStatus = 503; fixture.CatalogCode = "QUESTION_SERVICE_UNAVAILABLE"; break;
            case "429": fixture.CatalogStatus = 429; break;
            case "400": fixture.CatalogStatus = 400; fixture.CatalogCode = "QUESTION_INVALID_REQUEST"; break;
            case "bare-404": fixture.CatalogStatus = 404; fixture.CatalogCode = string.Empty; break;
            case "422-mismatch": fixture.CatalogStatus = 422; fixture.CatalogCode = "QUESTION_TARGET_NOT_FOUND"; break;
            default: fixture.CatalogDelay = TimeSpan.FromSeconds(2); break;
        }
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
            while (fixture.Targets.IsEmpty && DateTimeOffset.UtcNow < deadline)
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
        Assert.Single(fixture.Targets);
        Assert.Equal(before, await fixture.FingerprintAsync());
    }

    [Theory]
    [InlineData("{\"type\":\"EnglishToChinese\",\"prompt\":\"p\",\"options\":[{\"text\":\"a\",\"isCorrect\":true},{\"text\":\"b\"},{\"text\":\"c\",\"isCorrect\":false},{\"text\":\"d\",\"isCorrect\":false}]}")]
    [InlineData("{\"type\":\"ChineseToEnglish\",\"prompt\":\"p\",\"options\":[{\"text\":\"a\",\"isCorrect\":true},{\"text\":\"b\",\"isCorrect\":false}]}")]
    [InlineData("{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[\"e\",\"x\",\"p\",\"l\",\"o\",\"d\",\"e\"],\"answerWord\":\"explode\"}")]
    [InlineData("{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[\"e\",null,\"p\"],\"answerWord\":\"explode\"}")]
    [InlineData("{\"type\":\"Spelling\",\"prompt\":\"p\",\"pattern\":[\"e\",null],\"answerWord\":\"ex\"}")]
    [InlineData("{\"word\":\"explode\",\"wordId\":\"word-A\",\"meaningId\":\"meaning-A\",\"chineseToEnglish\":false,\"options\":[{\"meaning\":\"a\",\"isCorrect\":true,\"wordId\":\"w\"},{\"meaning\":\"b\",\"isCorrect\":false,\"wordId\":\"x\"},{\"meaning\":\"c\",\"isCorrect\":false,\"wordId\":\"y\"},{\"meaning\":\"d\",\"isCorrect\":false,\"wordId\":\"z\"}]}")]
    public async Task ResponsesBreakingTheContractWriteNothing(string data)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await SeedAsync(fixture, true);
        fixture.CatalogData = data;
        await fixture.StartHttpAsync();
        var before = await fixture.FingerprintAsync();

        using var response = await fixture.Client.PostAsJsonAsync(NextPath(fixture, true), new { });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(before, await fixture.FingerprintAsync());
        Assert.Single(fixture.Targets);
    }

    [Fact]
    public async Task PreUpgradeQuestionsAndHistoryStayUnchangedAndPendingOnesAreJudgedWithoutLexarbor()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var ended = await fixture.PlanAsync(VocabPlanStatus.Ended);
        await fixture.CardAsync("history", "meaning", ended);
        // History: answered choice and fill questions with attempts, card updates and review logs.
        var answeredChoice = await fixture.QuestionAsync(ended, word: "history", meaning: "meaning", answered: false, issued: DateTimeOffset.UtcNow.AddMinutes(-5));
        var answeredFill = await FillAsync(fixture, ended, "go-to", ["g", null, "-", "t", null], DateTimeOffset.UtcNow.AddMinutes(-4));
        await using (var context = fixture.Context())
        {
            var service = fixture.Service(context);
            await service.AnswerAsync(answeredChoice.Id, fixture.StudentId, answeredChoice.CorrectOptionId, false, 100, FreeReviewFixture.Day);
            await service.AnswerAsync(answeredFill.Id, fixture.StudentId, null, false, 100, FreeReviewFixture.Day, letters: ["X", "Y"]);
        }
        // Expired and pending questions with the earlier two-option choice snapshot and a Unicode scalar pattern.
        var expiredChoice = await fixture.QuestionAsync(null, word: "expired-choice", meaning: "m", wordId: "w-ec", meaningId: "m-ec", answered: false, issued: DateTimeOffset.UtcNow.AddMinutes(-3));
        var expiredFill = await FillAsync(fixture, null, "abc", ["a", null, "c"], DateTimeOffset.UtcNow.AddMinutes(-3));
        await fixture.ExecuteAsync($"UPDATE vocab_issued_question SET expires_at=now()-interval '1 second' WHERE id IN ('{expiredChoice.Id}','{expiredFill.Id}')");
        var pendingChoice = await fixture.QuestionAsync(null, word: "pending-choice", meaning: "m", wordId: "w-pc", meaningId: "m-pc", answered: false, issued: DateTimeOffset.UtcNow.AddMinutes(-2));
        var pendingFill = await FillAsync(fixture, null, "𐐀A-C 😀", ["𐐀", null, "-", null, " ", "😀"], DateTimeOffset.UtcNow.AddMinutes(-1));
        Assert.Equal(2, pendingChoice.Options.Count);

        var before = await fixture.FingerprintAsync();
        for (var startup = 0; startup < 2; startup++)
        {
            await using var context = fixture.Context();
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        }
        Assert.Equal(before, await fixture.FingerprintAsync());

        await fixture.StartHttpAsync();
        await fixture.StopCatalogAsync();
        var history = await RowsAsync(fixture, answeredChoice.Id, answeredFill.Id, expiredChoice.Id, expiredFill.Id);

        var firstPending = await NextAsync(fixture, true);
        Assert.Equal(pendingChoice.Id, firstPending.GetProperty("id").GetGuid());
        Assert.Equal(pendingChoice.Options.Select(option => option.OptionId), firstPending.GetProperty("options").EnumerateArray().Select(x => x.GetProperty("optionId").GetGuid()));
        using (var answer = await AnswerAsync(fixture, pendingChoice.Id, new { optionId = pendingChoice.CorrectOptionId }))
            Assert.Equal("Correct", (await DataAsync(answer)).GetProperty("result").GetString());
        var secondPending = await NextAsync(fixture, true);
        Assert.Equal(pendingFill.Id, secondPending.GetProperty("id").GetGuid());
        Assert.Equal(pendingFill.LetterPattern, secondPending.GetProperty("pattern").EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Null ? null : x.GetString()));
        using (var answer = await AnswerAsync(fixture, pendingFill.Id, new { letters = new[] { "a", "c" } }))
        {
            var result = await DataAsync(answer);
            Assert.Equal("Correct", result.GetProperty("result").GetString());
            Assert.Equal("𐐀A-C 😀", result.GetProperty("correctWord").GetString());
        }
        foreach (var expired in new[] { expiredChoice.Id, expiredFill.Id })
        {
            using var late = await AnswerAsync(fixture, expired, expired == expiredFill.Id ? new { letters = new[] { "b" } } : new { optionId = expiredChoice.CorrectOptionId });
            Assert.Equal(HttpStatusCode.Gone, late.StatusCode);
        }

        Assert.Empty(fixture.Targets);
        Assert.Equal(history, await RowsAsync(fixture, answeredChoice.Id, answeredFill.Id, expiredChoice.Id, expiredFill.Id));
        Assert.Equal("4", await fixture.ScalarAsync("SELECT count(*) FROM vocab_attempt"));
        Assert.Equal("6", await fixture.ScalarAsync("SELECT count(*) FROM vocab_issued_question"));
    }

    private static Task<string> RowsAsync(FreeReviewFixture fixture, params Guid[] ids) => fixture.ScalarAsync($"""
        SELECT jsonb_build_array(
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY id) FROM vocab_issued_question x WHERE id IN ('{string.Join("','", ids)}')),
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY issued_question_id) FROM vocab_attempt x WHERE issued_question_id IN ('{string.Join("','", ids)}')),
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY student_id,word_key,meaning_key) FROM vocab_memory_card x WHERE word_key IN ('history','go-to')),
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY id) FROM vocab_review_log x WHERE word_key IN ('history','go-to')))::text
        """);

    private static async Task<VocabIssuedQuestionModel> FillAsync(FreeReviewFixture fixture, Guid? plan, string answer, List<string?> pattern, DateTimeOffset issued)
    {
        var question = new VocabIssuedQuestionModel
        {
            Id = Guid.NewGuid(), StudentId = fixture.StudentId, PlanId = plan, Kind = VocabQuestionKind.Review,
            WordKey = answer, MeaningKey = "meaning", BookId = "book-A", WordId = "w-" + answer, MeaningId = "m-" + answer,
            Direction = VocabQuestionDirection.FillLetters, Prompt = "中文释义", AnswerWord = answer, LetterPattern = pattern,
            Options = [], CorrectOptionId = null, IssuedAt = issued, ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(30),
        };
        await using var context = fixture.Context();
        await new VocabIssuedQuestionRepository(context).AddRangeAsync([question]);
        await context.SaveChangesAsync();
        return question;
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

    private static Task<HttpResponseMessage> AnswerAsync(FreeReviewFixture fixture, Guid id, object action)
    {
        var body = JsonSerializer.SerializeToNode(action)!.AsObject();
        body["studentId"] = fixture.StudentId;
        body["elapsedMs"] = 100;
        body["localDate"] = "2026-10-11";
        body["tzOffsetMinutes"] = 480;
        return fixture.Client.PostAsync($"/api/vocabulary/questions/{id}/answer", new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"));
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
    }
}
