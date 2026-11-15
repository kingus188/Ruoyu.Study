using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyFillLettersAnswerPostgresTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PendingDailyAndFreeQuestionsReuseExactlySixSafeFields(bool free)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = free ? (Guid?)null : await fixture.PlanAsync(VocabPlanStatus.Active);
        var question = await SeedAsync(fixture, plan, "𐐀A-C 😀", ["𐐀", null, "-", null, " ", "😀"]);
        if (plan is not null) await SeedDayAsync(fixture, plan.Value, question);
        await fixture.StartHttpAsync();
        var before = await fixture.FingerprintAsync();
        var path = free ? fixture.Next() : $"/api/vocabulary/students/{fixture.StudentId}/questions/next?localDate=2026-10-11&tzOffsetMinutes=0";
        for (var i = 0; i < 2; i++)
        {
            using var response = await fixture.Client.PostAsJsonAsync(path, free ? (object)new { } : new { mode = "review" });
            var item = (await DataAsync(response)).GetProperty("question");
            Assert.Equal(new[] { "direction", "expiresAt", "id", "kind", "pattern", "prompt" }, item.EnumerateObject().Select(x => x.Name).Order().ToArray());
            Assert.Equal(question.Id, item.GetProperty("id").GetGuid());
            Assert.Equal("FillLetters", item.GetProperty("direction").GetString());
            Assert.Equal(question.LetterPattern, item.GetProperty("pattern").EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Null ? null : x.GetString()).ToList());
            var text = item.GetRawText();
            Assert.DoesNotContain("answer-canary", text);
            Assert.DoesNotContain("option-canary", text);
            Assert.DoesNotContain(question.AnswerWord!, item.ToString());
        }
        Assert.Empty(fixture.Targets);
        Assert.Equal(before, await fixture.FingerprintAsync());
    }

    [Theory]
    [InlineData(15000, false, "p", "Correct", "Good")]
    [InlineData(15001, false, "P", "Correct", "Hard")]
    [InlineData(1, false, "z", "Wrong", "Again")]
    [InlineData(1, true, "", "Unknown", "Again")]
    public async Task TypedAndUnknownResultsPersistOriginalCaseAndRevealAnswerOnlyAfterJudging(int elapsed, bool unknown, string first, string result, string rating)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var question = await SeedAsync(fixture);
        await fixture.StartHttpAsync();
        var payload = unknown ? (object)new { unknown = true } : new { letters = new[] { first, "O", "e" }, unknown = false };
        using var response = await AnswerAsync(fixture, question, payload, elapsed);
        var data = await DataAsync(response);
        Assert.Equal(new[] { "correctOptionId", "correctWord", "dueAt", "questionId", "rating", "result" }, data.EnumerateObject().Select(x => x.Name).Order().ToArray());
        Assert.Equal(result, data.GetProperty("result").GetString());
        Assert.Equal(rating, data.GetProperty("rating").GetString());
        Assert.Equal("explode", data.GetProperty("correctWord").GetString());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("correctOptionId").ValueKind);
        await using var context = fixture.Context();
        var attempt = await new VocabAttemptRepository(context).FindByQuestionIdAsync(question.Id);
        Assert.NotNull(attempt);
        Assert.Equal(unknown ? null : new[] { first, "O", "e" }, attempt.FilledLetters);
        Assert.Null(attempt.SelectedOptionId);
        Assert.True(attempt.ElapsedMs >= elapsed);
        Assert.Single(await context.MemoryReviewLogs.ToListAsync());
        Assert.NotNull((await new VocabIssuedQuestionRepository(context).FindByIdAsync(question.Id))!.AnsweredAt);
    }

    [Fact]
    public async Task SupplementaryLettersUseScalarCaseComparisonAndServerElapsedTime()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var question = await SeedAsync(fixture, answer: "a𐐀-C", pattern: ["a", null, "-", null]);
        await fixture.ExecuteAsync($"UPDATE vocab_issued_question SET issued_at=now()-interval '16 seconds' WHERE id='{question.Id}'");
        await fixture.StartHttpAsync();
        using var response = await AnswerAsync(fixture, question, new { letters = new[] { "𐐨", "c" } }, 0);
        var data = await DataAsync(response);
        Assert.Equal("Correct", data.GetProperty("result").GetString());
        Assert.Equal("Hard", data.GetProperty("rating").GetString());
        await using var context = fixture.Context();
        Assert.Equal(new[] { "𐐨", "c" }, (await new VocabAttemptRepository(context).FindByQuestionIdAsync(question.Id))!.FilledLetters);
    }

    [Fact]
    public async Task MoreThan64BlanksRemainAnswerable()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var question = await SeedAsync(fixture, answer: new string('a', 66), pattern: new[] { "a" }.Concat(Enumerable.Repeat<string?>(null, 65)).ToList());
        await fixture.StartHttpAsync();
        using var response = await AnswerAsync(fixture, question, new { letters = Enumerable.Repeat("A", 65).ToArray() });
        Assert.Equal("Correct", (await DataAsync(response)).GetProperty("result").GetString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task InvalidActionsAndLetterShapesReturnFixed400AndChangeNoFacts(bool free, bool answered)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = free ? (Guid?)null : await fixture.PlanAsync(VocabPlanStatus.Active);
        var question = await SeedAsync(fixture, plan);
        await fixture.CardAsync(question.WordKey, question.MeaningKey, plan);
        if (plan is not null) await SeedDayAsync(fixture, plan.Value, question);
        await fixture.StartHttpAsync();
        JsonElement? first = null;
        if (answered)
        {
            using var response = await AnswerAsync(fixture, question, new { unknown = true });
            first = await DataAsync(response);
            await fixture.ExecuteAsync($"UPDATE vocab_issued_question SET expires_at=now()-interval '1 second' WHERE id='{question.Id}'");
        }
        var before = await fixture.FingerprintAsync();
        string[] actions = [
            "\"letters\":null", "\"letters\":\"poe\"", "\"letters\":12", "\"letters\":{}", "\"letters\":[]",
            "\"letters\":[\"p\"]", "\"letters\":[\"p\",\"o\"]", "\"letters\":[\"p\",\"o\",\"e\",\"a\"]", "\"letters\":[null,\"o\",\"e\"]",
            "\"letters\":[1,\"o\",\"e\"]", "\"letters\":[{},\"o\",\"e\"]", "\"letters\":[true,\"o\",\"e\"]",
            "\"letters\":[\"\",\"o\",\"e\"]", "\"letters\":[\"pp\",\"o\",\"e\"]", "\"letters\":[\"é\",\"o\",\"e\"]",
            "\"letters\":[\"1\",\"o\",\"e\"]", "\"letters\":[\"😀\",\"o\",\"e\"]", "\"letters\":[\"-\",\"o\",\"e\"]",
            "\"letters\":[\"p\",\"o\",\"e\"],\"unknown\":true", $"\"letters\":[\"p\",\"o\",\"e\"],\"optionId\":\"{Guid.NewGuid()}\"",
            "\"letters\":[\"\\uD800\",\"o\",\"e\"]", "\"letters\":[\"\\uDC00\",\"o\",\"e\"]",
            $"\"optionId\":\"{Guid.NewGuid()}\"", "\"unknown\":false", ""
        ];
        foreach (var action in actions)
        {
            using var response = await AnswerJsonAsync(fixture, question, action);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var error = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("VOCAB_LETTERS_INVALID", error.GetProperty("code").GetString());
            Assert.Equal(new VocabLettersInvalidException().Message, error.GetProperty("message").GetString());
            Assert.Equal(before, await fixture.FingerprintAsync());
        }
        if (first is not null)
        {
            foreach (var action in new object[] { new { letters = new[] { "p", "o", "e" } }, new { letters = new[] { "z", "o", "e" } }, new { unknown = true } })
            {
                using var response = await AnswerAsync(fixture, question, action);
                var replay = await DataAsync(response);
                foreach (var field in new[] { "result", "rating", "correctWord" })
                    Assert.Equal(first.Value.GetProperty(field).GetString(), replay.GetProperty(field).GetString());
                Assert.Equal(before, await fixture.FingerprintAsync());
            }
        }
    }

    [Theory]
    [InlineData(VocabQuestionDirection.EnglishToChinese)]
    [InlineData(VocabQuestionDirection.ChineseToEnglish)]
    public async Task AnsweredChoiceQuestionsValidateActionsAndReplayTheFirstResult(VocabQuestionDirection direction)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var question = await fixture.QuestionAsync(null, answered: false, issued: DateTimeOffset.UtcNow);
        await fixture.ExecuteAsync($"UPDATE vocab_issued_question SET direction={(int)direction} WHERE id='{question.Id}'");
        await fixture.StartHttpAsync();
        using var firstResponse = await AnswerAsync(fixture, question, new { unknown = true });
        var first = await DataAsync(firstResponse);
        await fixture.ExecuteAsync($"UPDATE vocab_issued_question SET expires_at=now()-interval '1 second' WHERE id='{question.Id}'");
        var before = await fixture.FingerprintAsync();
        foreach (var action in new[] { "", "\"unknown\":false" })
        {
            using var response = await AnswerJsonAsync(fixture, question, action);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var error = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("VOCAB_OPTION_INVALID", error.GetProperty("code").GetString());
            Assert.Equal("Either optionId or unknown is required.", error.GetProperty("message").GetString());
            Assert.Equal(before, await fixture.FingerprintAsync());
        }
        using (var response = await AnswerAsync(fixture, question, new { optionId = question.CorrectOptionId, unknown = true }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var error = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("VOCAB_OPTION_INVALID", error.GetProperty("code").GetString());
            Assert.Equal("Send either optionId or unknown, not both.", error.GetProperty("message").GetString());
            Assert.Equal(before, await fixture.FingerprintAsync());
        }
        foreach (var action in new[] { "\"letters\":[\"a\"]", "\"letters\":[\"p\",\"o\",\"e\"]", "\"letters\":null" })
        {
            using var response = await AnswerJsonAsync(fixture, question, action);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var error = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("VOCAB_LETTERS_INVALID", error.GetProperty("code").GetString());
            Assert.Equal(new VocabLettersInvalidException().Message, error.GetProperty("message").GetString());
            Assert.Equal(before, await fixture.FingerprintAsync());
        }
        // Saved-result replay has never required the new option to belong to the saved question.
        foreach (var action in new object[] { new { optionId = question.CorrectOptionId }, new { optionId = Guid.NewGuid() }, new { unknown = true } })
        {
            using var response = await AnswerAsync(fixture, question, action);
            var replay = await DataAsync(response);
            foreach (var field in new[] { "result", "rating" })
                Assert.Equal(first.GetProperty(field).GetString(), replay.GetProperty(field).GetString());
            Assert.Equal(first.GetProperty("questionId").GetGuid(), replay.GetProperty("questionId").GetGuid());
            Assert.Equal(first.GetProperty("correctOptionId").GetGuid(), replay.GetProperty("correctOptionId").GetGuid());
            Assert.Equal(first.GetProperty("dueAt").GetDateTimeOffset().ToUnixTimeMilliseconds(), replay.GetProperty("dueAt").GetDateTimeOffset().ToUnixTimeMilliseconds());
            Assert.Equal(before, await fixture.FingerprintAsync());
        }
    }

    [Theory]
    [InlineData(VocabQuestionDirection.EnglishToChinese)]
    [InlineData(VocabQuestionDirection.ChineseToEnglish)]
    public async Task ChoiceQuestionsRejectLettersAndKeepExistingResponseShape(VocabQuestionDirection direction)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var question = await fixture.QuestionAsync(null, answered: false, issued: DateTimeOffset.UtcNow);
        await fixture.ExecuteAsync($"UPDATE vocab_issued_question SET direction={(int)direction} WHERE id='{question.Id}'");
        await fixture.StartHttpAsync();
        var before = await fixture.FingerprintAsync();
        using (var invalid = await AnswerAsync(fixture, question, new { letters = new[] { "a" } }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Equal("VOCAB_LETTERS_INVALID", (await invalid.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }
        Assert.Equal(before, await fixture.FingerprintAsync());
        using var response = await AnswerAsync(fixture, question, new { optionId = question.CorrectOptionId });
        var data = await DataAsync(response);
        Assert.Equal(new[] { "correctOptionId", "dueAt", "questionId", "rating", "result" }, data.EnumerateObject().Select(x => x.Name).Order().ToArray());
        Assert.Equal(question.CorrectOptionId, data.GetProperty("correctOptionId").GetGuid());
        await using var context = fixture.Context();
        Assert.Null((await new VocabAttemptRepository(context).FindByQuestionIdAsync(question.Id))!.FilledLetters);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConcurrentConflictingAnswersPersistOneResultAndOneRatingThenReplayCurrentCardDue(bool free)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = free ? (Guid?)null : await fixture.PlanAsync(VocabPlanStatus.Active);
        var question = await SeedAsync(fixture, plan);
        if (plan is not null) await SeedDayAsync(fixture, plan.Value, question);
        await fixture.StartHttpAsync();
        var responses = await Task.WhenAll(
            AnswerAsync(fixture, question, new { letters = new[] { "P", "O", "E" } }),
            AnswerAsync(fixture, question, new { letters = new[] { "z", "o", "e" } }));
        using var a = responses[0];
        using var b = responses[1];
        var first = await DataAsync(a);
        var concurrent = await DataAsync(b);
        foreach (var field in new[] { "result", "rating", "correctWord" })
            Assert.Equal(first.GetProperty(field).GetString(), concurrent.GetProperty(field).GetString());
        using var replay = await AnswerAsync(fixture, question, new { unknown = true });
        var again = await DataAsync(replay);
        Assert.Equal(first.GetProperty("result").GetString(), again.GetProperty("result").GetString());
        Assert.Equal(first.GetProperty("rating").GetString(), again.GetProperty("rating").GetString());
        Assert.Equal(first.GetProperty("correctWord").GetString(), again.GetProperty("correctWord").GetString());
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_attempt"));
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_review_log"));
        Assert.Equal("1", await fixture.ScalarAsync("SELECT reps FROM vocab_memory_card"));
        Assert.Equal(free ? "0" : "1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_plan_day WHERE completed_at IS NOT NULL"));
        await using var context = fixture.Context();
        var saved = (await new VocabAttemptRepository(context).FindByQuestionIdAsync(question.Id))!;
        Assert.Equal(saved.Result.ToString(), first.GetProperty("result").GetString());
        Assert.Equal(saved.Rating.ToString(), first.GetProperty("rating").GetString());
        var due = DateTimeOffset.UtcNow.AddDays(20);
        await fixture.ExecuteAsync($"UPDATE vocab_memory_card SET due_at='{due:O}'");
        using var current = await AnswerAsync(fixture, question, new { letters = new[] { "p", "o", "e" } });
        Assert.Equal(due.ToUnixTimeMilliseconds(), (await DataAsync(current)).GetProperty("dueAt").GetDateTimeOffset().ToUnixTimeMilliseconds());
    }

    [Theory]
    [InlineData("before-save")]
    [InlineData("after-attempt-save")]
    [InlineData("rating")]
    [InlineData("progress")]
    public async Task FailedAnswerRollsBackEveryWriteAndRetryCompletesOnce(string failure)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = await fixture.PlanAsync(VocabPlanStatus.Active);
        var question = await SeedAsync(fixture, plan);
        await SeedDayAsync(fixture, plan, question);
        var before = await fixture.FingerprintAsync();
        await using (var context = fixture.Context())
        {
            using var token = new CancellationTokenSource();
            if (failure is "rating" or "progress")
            {
                await fixture.ExecuteAsync(failure == "rating"
                    ? "ALTER TABLE vocab_review_log ADD CONSTRAINT test_reject_rating CHECK (false)"
                    : "ALTER TABLE vocab_plan_day ADD CONSTRAINT test_reject_progress CHECK (completed_at IS NULL)");
                await Assert.ThrowsAsync<DbUpdateException>(() => fixture.Service(context)
                    .AnswerAsync(question.Id, fixture.StudentId, null, false, 100, FreeReviewFixture.Day, letters: ["p", "o", "e"]));
            }
            else
            {
                var unit = new CancelAtSave(new UnitOfWork(context), token, failure == "after-attempt-save");
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service(context, unit)
                    .AnswerAsync(question.Id, fixture.StudentId, null, false, 100, FreeReviewFixture.Day, token.Token, ["p", "o", "e"]));
            }
        }
        Assert.Equal(before, await fixture.FingerprintAsync());
        if (failure == "rating") await fixture.ExecuteAsync("ALTER TABLE vocab_review_log DROP CONSTRAINT test_reject_rating");
        if (failure == "progress") await fixture.ExecuteAsync("ALTER TABLE vocab_plan_day DROP CONSTRAINT test_reject_progress");

        await using (var context = fixture.Context())
        {
            var result = await fixture.Service(context)
                .AnswerAsync(question.Id, fixture.StudentId, null, false, 100, FreeReviewFixture.Day, letters: ["p", "o", "e"]);
            Assert.Equal(VocabAttemptResult.Correct, result.Result);
            Assert.Equal("explode", result.CorrectWord);
        }
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_attempt"));
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_review_log"));
        Assert.Equal("1", await fixture.ScalarAsync("SELECT reps FROM vocab_memory_card"));
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_plan_day WHERE completed_at IS NOT NULL"));
        var settled = await fixture.FingerprintAsync();
        await using (var context = fixture.Context())
        {
            var replay = await fixture.Service(context).AnswerAsync(question.Id, fixture.StudentId, null, true, 100, FreeReviewFixture.Day);
            Assert.Equal(VocabAttemptResult.Correct, replay.Result);
        }
        Assert.Equal(settled, await fixture.FingerprintAsync());
    }

    [Fact]
    public async Task MissingForeignAndExpiredRetain404And410WithoutWrites()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var question = await SeedAsync(fixture);
        await fixture.StartHttpAsync();
        var before = await fixture.FingerprintAsync();
        var id = question.Id;
        question.Id = Guid.NewGuid();
        using (var missing = await AnswerAsync(fixture, question, new { unknown = true }))
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        question.Id = id;
        using (var foreign = await fixture.Client.PostAsJsonAsync($"/api/vocabulary/questions/{id}/answer", new
        {
            studentId = Guid.NewGuid(), letters = new[] { "p", "o", "e" }, elapsedMs = 100, localDate = "2026-10-11", tzOffsetMinutes = 0,
        }))
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(before, await fixture.FingerprintAsync());
        await fixture.ExecuteAsync($"UPDATE vocab_issued_question SET expires_at=now()-interval '1 second' WHERE id='{id}'");
        before = await fixture.FingerprintAsync();
        using (var expired = await AnswerAsync(fixture, question, new { unknown = true }))
            Assert.Equal(HttpStatusCode.Gone, expired.StatusCode);
        Assert.Equal(before, await fixture.FingerprintAsync());
    }

    private sealed class CancelAtSave(IUnitOfWork inner, CancellationTokenSource source, bool after) : IUnitOfWork
    {
        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (!after) source.Cancel();
            var count = await inner.SaveChangesAsync(cancellationToken);
            if (after) source.Cancel();
            return count;
        }
        public Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken = default) =>
            inner.InTransactionAsync(work, cancellationToken);
        public void DiscardChanges() => inner.DiscardChanges();
    }

    private static async Task<VocabIssuedQuestionModel> SeedAsync(FreeReviewFixture fixture, Guid? plan = null, string answer = "explode", List<string?>? pattern = null)
    {
        var now = DateTimeOffset.UtcNow;
        var question = new VocabIssuedQuestionModel
        {
            Id = Guid.NewGuid(), StudentId = fixture.StudentId, PlanId = plan, Kind = VocabQuestionKind.Review,
            WordKey = answer, MeaningKey = "meaning", BookId = "answer-canary-book", WordId = "answer-canary-word", MeaningId = "answer-canary-meaning",
            Direction = VocabQuestionDirection.FillLetters, Prompt = "中文释义", AnswerWord = answer,
            LetterPattern = pattern ?? ["e", "x", null, "l", null, "d", null],
            Options = [new(Guid.NewGuid(), "option-canary")], CorrectOptionId = null, IssuedAt = now, ExpiresAt = now.AddMinutes(30),
        };
        await using var context = fixture.Context();
        await new VocabIssuedQuestionRepository(context).AddRangeAsync([question]);
        await context.SaveChangesAsync();
        return question;
    }

    private static async Task SeedDayAsync(FreeReviewFixture fixture, Guid plan, VocabIssuedQuestionModel question)
    {
        await using var context = fixture.Context();
        await new VocabPlanDayRepository(context).AddAsync(new VocabPlanDayModel
        {
            PlanId = plan, LocalDate = FreeReviewFixture.Day, NewWordsTarget = 1, DueInScope = [new(question.WordKey, question.MeaningKey)],
            Tasks = new VocabDailyTasks { QuestionIds = [question.Id] },
            CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
        });
        await context.SaveChangesAsync();
    }

    private static Task<HttpResponseMessage> AnswerAsync(FreeReviewFixture fixture, VocabIssuedQuestionModel question, object action, int elapsed = 100)
    {
        var json = JsonSerializer.SerializeToElement(action);
        return AnswerJsonAsync(fixture, question, string.Join(",", json.EnumerateObject().Select(p => JsonSerializer.Serialize(p.Name) + ":" + p.Value.GetRawText())), elapsed);
    }

    private static Task<HttpResponseMessage> AnswerJsonAsync(FreeReviewFixture fixture, VocabIssuedQuestionModel question, string action, int elapsed = 100)
    {
        var body = $"{{\"studentId\":\"{fixture.StudentId}\",\"elapsedMs\":{elapsed},\"localDate\":\"2026-10-11\",\"tzOffsetMinutes\":0{(action.Length == 0 ? "" : "," + action)}}}";
        return fixture.Client.PostAsync($"/api/vocabulary/questions/{question.Id}/answer", new StringContent(body, Encoding.UTF8, "application/json"));
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
    }
}
