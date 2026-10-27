using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;
using Xunit.Abstractions;

namespace Ruoyu.Study.Student.Domain.Tests;

[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyFreeReviewPostgresTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("localDate=2026-10-11")]
    [InlineData("localDate=2026-10-11&tzOffsetMinutes=841")]
    [InlineData("localDate=2026-10-11&tzOffsetMinutes=-721")]
    [InlineData("localDate=10/11/2026&tzOffsetMinutes=0")]
    [InlineData("localDate=2026-02-30&tzOffsetMinutes=0")]
    [InlineData("localDate=2026-10-11&localDate=2026-10-11&tzOffsetMinutes=0")]
    [InlineData("localDate=2026-10-11&tzOffsetMinutes=0&tzOffsetMinutes=0")]
    [InlineData("localDate=2026-10-11&tzOffsetMinutes=0&mode=new")]
    public async Task InvalidQueriesDoNotWrite(string query)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); await fixture.StartHttpAsync();
        var fingerprint = await fixture.FingerprintAsync();
        using var get = await fixture.Client.GetAsync(fixture.Reviews(query: query));
        using var next = await fixture.Client.PostAsJsonAsync(fixture.Next(query: query), new { });
        Assert.Equal(HttpStatusCode.BadRequest, get.StatusCode); Assert.Equal(HttpStatusCode.BadRequest, next.StatusCode);
        Assert.Equal(fingerprint, await fixture.FingerprintAsync()); Assert.Empty(fixture.Targets);
    }

    [Fact]
    public async Task MissingStudentEmptyIdAndInvalidBodyAreRejected()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); await fixture.StartHttpAsync();
        using var get = await fixture.Client.GetAsync(fixture.Reviews(Guid.NewGuid())); await ErrorAsync(get, HttpStatusCode.NotFound, "VOCAB_STUDENT_NOT_FOUND");
        using var next = await fixture.Client.PostAsJsonAsync(fixture.Next(Guid.NewGuid()), new { }); await ErrorAsync(next, HttpStatusCode.NotFound, "VOCAB_STUDENT_NOT_FOUND");
        using var empty = await fixture.Client.GetAsync(fixture.Reviews(Guid.Empty)); Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        using var body = await fixture.Client.PostAsJsonAsync(fixture.Next(), new { mode = "new" }); Assert.Equal(HttpStatusCode.BadRequest, body.StatusCode);
        using var array = await fixture.Client.PostAsJsonAsync(fixture.Next(), Array.Empty<string>()); Assert.Equal(HttpStatusCode.BadRequest, array.StatusCode);
        Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM vocab_issued_question"));
    }

    [Theory]
    [InlineData(VocabPlanStatus.Completed)]
    [InlineData(VocabPlanStatus.Ended)]
    public async Task ReadonlySnapshotAndNoDueDoNotCreateDayOrPlan(VocabPlanStatus status)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); await fixture.PlanAsync(status); await fixture.StartHttpAsync();
        var fingerprint = await fixture.FingerprintAsync();
        using var get = await fixture.Client.GetAsync(fixture.Reviews()); var snapshot = await DataAsync(get);
        Assert.Equal(fixture.StudentId, snapshot.GetProperty("studentId").GetGuid()); Assert.Equal("2026-10-11", snapshot.GetProperty("localDate").GetString());
        Assert.Equal(0, snapshot.GetProperty("allDue").GetInt32());
        using var next = await fixture.Client.PostAsJsonAsync(fixture.Next(), new { }); var done = await DataAsync(next);
        Assert.Equal("no-due-reviews", done.GetProperty("reason").GetString());
        Assert.Equal(fingerprint, await fixture.FingerprintAsync()); Assert.Empty(fixture.Targets);
        using var old = await fixture.Client.GetAsync($"/api/vocabulary/students/{fixture.StudentId}/today?localDate=2026-10-11&tzOffsetMinutes=0");
        var daily = await DataAsync(old);
        Assert.Equal(0, daily.GetProperty("learning").GetProperty("required").GetInt32());
        Assert.Equal("2", await fixture.ScalarAsync("SELECT count(*) FROM vocab_plan"));
        Assert.Equal("1", await fixture.ScalarAsync($"SELECT count(*) FROM vocab_plan WHERE status={(int)status}"));
        using var oldNext = await fixture.Client.PostAsJsonAsync($"/api/vocabulary/students/{fixture.StudentId}/questions/next?localDate=2026-10-11&tzOffsetMinutes=0", new { mode = "review" });
        Assert.Equal("daily-reviews-completed", (await DataAsync(oldNext)).GetProperty("reason").GetString());
    }

    [Fact]
    public async Task ActivePlanIsAConflictForBothFreeEndpoints()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); await fixture.PlanAsync(VocabPlanStatus.Active); await fixture.CardAsync(); await fixture.StartHttpAsync();
        var before = await fixture.FingerprintAsync();
        using var get = await fixture.Client.GetAsync(fixture.Reviews()); await ErrorAsync(get, HttpStatusCode.Conflict, "VOCAB_PLAN_ACTIVE_EXISTS");
        using var next = await fixture.Client.PostAsJsonAsync(fixture.Next(), new { }); await ErrorAsync(next, HttpStatusCode.Conflict, "VOCAB_PLAN_ACTIVE_EXISTS");
        Assert.Equal(before, await fixture.FingerprintAsync()); Assert.Empty(fixture.Targets);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task LatestCompleteCrossBookTargetAndQueueSeparation(bool active, bool direction)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var oldPlan = await fixture.PlanAsync(VocabPlanStatus.Ended);
        await fixture.CardAsync(firstPlan: oldPlan);
        await fixture.QuestionAsync(oldPlan, book: "obsolete", wordId: "obsolete", issued: DateTimeOffset.UtcNow.AddDays(-4));
        await fixture.QuestionAsync(oldPlan, book: "book-A", wordId: "word-A", meaningId: "meaning-A");
        var otherStudent = Guid.NewGuid(); await fixture.SeedStudentAsync(otherStudent);
        await fixture.QuestionAsync(null, book: "other-book", wordId: "other-word", student: otherStudent, issued: DateTimeOffset.UtcNow.AddDays(-1));
        Guid? activePlan = active ? await fixture.PlanAsync(VocabPlanStatus.Active, "book-B") : null;
        // The unrelated queue is valid but must not be consumed by this entry point.
        var otherQueue = await fixture.QuestionAsync(active ? null : oldPlan, word: "other", meaning: "other", answered: false);
        fixture.Flip = direction; await fixture.StartHttpAsync();
        using var next = await fixture.Client.PostAsJsonAsync(active
            ? $"/api/vocabulary/students/{fixture.StudentId}/questions/next?localDate=2026-10-11&tzOffsetMinutes=0" : fixture.Next(),
            active ? (object)new { mode = "review" } : new { });
        var data = await DataAsync(next); var q = data.GetProperty("question"); var id = q.GetProperty("id").GetGuid();
        Assert.NotEqual(otherQueue.Id, id); Assert.Equal(direction ? "ChineseToEnglish" : "EnglishToChinese", q.GetProperty("direction").GetString());
        Assert.DoesNotContain("correct", q.GetRawText(), StringComparison.OrdinalIgnoreCase); Assert.DoesNotContain("wordId", q.GetRawText(), StringComparison.Ordinal);
        var target = Assert.Single(fixture.Targets);
        Assert.Equal("book-A", target.GetProperty("bookId").GetString()); Assert.Equal("word-A", target.GetProperty("wordId").GetString()); Assert.Equal("meaning-A", target.GetProperty("meaningId").GetString());
        Assert.True(target.GetProperty("sameEntryKind").GetBoolean()); Assert.False(target.TryGetProperty("unitId", out var unit) && unit.ValueKind != JsonValueKind.Null);
        await using var context = fixture.Context(); var entity = await context.VocabIssuedQuestions.SingleAsync(x => x.Id == id);
        Assert.Equal(activePlan, entity.PlanId); Assert.Equal("book-A", entity.BookId); Assert.Equal("take\na", entity.WordKey); Assert.Equal("a\nmeaning", entity.MeaningKey);
        using var retry = await fixture.Client.PostAsJsonAsync(active
            ? $"/api/vocabulary/students/{fixture.StudentId}/questions/next?localDate=2026-10-11&tzOffsetMinutes=0" : fixture.Next(),
            active ? (object)new { mode = "review" } : new { });
        Assert.Equal(id, (await DataAsync(retry)).GetProperty("question").GetProperty("id").GetGuid()); Assert.Single(fixture.Targets);
    }

    [Fact]
    public async Task ActiveDailyQueueDoesNotReuseOtherPlanOrFreePendingQuestions()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var oldPlan = await fixture.PlanAsync(VocabPlanStatus.Ended);
        var prior = await fixture.QuestionAsync(oldPlan, answered: false, issued: DateTimeOffset.UtcNow.AddMinutes(-1));
        await fixture.QuestionAsync(null, word: "free", meaning: "m", answered: false, issued: DateTimeOffset.UtcNow.AddMinutes(-2));
        await fixture.PlanAsync(VocabPlanStatus.Active, "book-B"); await fixture.StartHttpAsync();
        using var response = await fixture.Client.PostAsJsonAsync($"/api/vocabulary/students/{fixture.StudentId}/questions/next?localDate=2026-10-11&tzOffsetMinutes=0", new { mode = "review" });
        Assert.Equal("daily-reviews-completed", (await DataAsync(response)).GetProperty("reason").GetString());
        Assert.Empty(fixture.Targets);
        Assert.Equal("1", await fixture.ScalarAsync($"SELECT count(*) FROM vocab_issued_question WHERE id='{prior.Id}' AND answered_at IS NULL"));
    }

    [Fact]
    public async Task ExpiredFreePendingIsReplacedButHistoricalQuestionIsRetained()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); await fixture.CardAsync();
        var old = await fixture.QuestionAsync(null, answered: false, issued: DateTimeOffset.UtcNow.AddDays(-1));
        await fixture.ExecuteAsync($"UPDATE vocab_issued_question SET expires_at=now()-interval '1 second' WHERE id='{old.Id}'");
        await fixture.StartHttpAsync(); using var next = await fixture.Client.PostAsJsonAsync(fixture.Next(), new { });
        Assert.NotEqual(old.Id, (await DataAsync(next)).GetProperty("question").GetProperty("id").GetGuid());
        Assert.Equal("2", await fixture.ScalarAsync("SELECT count(*) FROM vocab_issued_question"));
        Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM vocab_attempt"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ScansPastFirstHundredMissingOrDeletedTargets(bool deleted)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = await fixture.PlanAsync(VocabPlanStatus.Ended); var due = DateTimeOffset.UtcNow.AddDays(-1);
        for (var i = 0; i < 101; i++)
        {
            var word = $"w{i:D3}"; await fixture.CardAsync(word, "m", due: due);
            if (deleted || i == 100) await fixture.QuestionAsync(plan, word: word, meaning: "m", wordId: word);
        }
        if (deleted) for (var i = 0; i < 100; i++) fixture.CatalogEntries.Remove($"w{i:D3}");
        await fixture.StartHttpAsync();
        using var next = await fixture.Client.PostAsJsonAsync(fixture.Next(), new { }); var id = (await DataAsync(next)).GetProperty("question").GetProperty("id").GetGuid();
        await using var context = fixture.Context(); Assert.Equal("w100", (await context.VocabIssuedQuestions.SingleAsync(x => x.Id == id)).WordKey);
        Assert.Equal(deleted ? 101 : 1, fixture.Targets.Count);
    }

    [Theory]
    [InlineData(404)]
    [InlineData(422)]
    public async Task UnreviewableDueIsDifferentFromNoDueAndKeepsHistory(int status)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); await fixture.CardAsync(); await fixture.QuestionAsync(null);
        // Same phrase with another meaning and separator collision is a distinct card.
        await fixture.CardAsync("take", "a\na\nmeaning"); await fixture.CardAsync("future", "m", due: DateTimeOffset.UtcNow.AddDays(1));
        fixture.CatalogStatus = status; await fixture.StartHttpAsync(); var before = await fixture.FingerprintAsync();
        using var get = await fixture.Client.GetAsync(fixture.Reviews()); Assert.Equal(2, (await DataAsync(get)).GetProperty("allDue").GetInt32());
        using var next = await fixture.Client.PostAsJsonAsync(fixture.Next(), new { }); Assert.Equal("no-reviewable-due-cards", (await DataAsync(next)).GetProperty("reason").GetString());
        Assert.Equal(before, await fixture.FingerprintAsync()); Assert.Single(fixture.Targets);
    }

    [Theory]
    [InlineData("wrong", "Again")]
    [InlineData("unknown", "Again")]
    [InlineData("slow", "Hard")]
    [InlineData("correct", "Good")]
    public async Task FreeAnswerUsesRealRatingAndNeverChangesPlanFacts(string choice, string rating)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); var old = await fixture.PlanAsync(VocabPlanStatus.Completed);
        await fixture.CardAsync(firstPlan: old); await fixture.QuestionAsync(old); await fixture.StartHttpAsync();
        using var next = await fixture.Client.PostAsJsonAsync(fixture.Next(), new { }); var id = (await DataAsync(next)).GetProperty("question").GetProperty("id").GetGuid();
        // A new plan after issuing cannot claim the free question's answer.
        await fixture.PlanAsync(VocabPlanStatus.Active, "book-B"); var planFacts = await fixture.PlanFactsAsync();
        Guid correct; Guid wrong;
        await using (var context = fixture.Context()) { var question = await new VocabIssuedQuestionRepository(context).FindByIdAsync(id); correct = question!.CorrectOptionId!.Value; wrong = question.Options.Single(x => x.OptionId != correct && x.Text == "option-1").OptionId; }
        var body = new
        {
            studentId = fixture.StudentId,
            optionId = choice == "unknown" ? (Guid?)null : choice == "wrong" ? wrong : correct,
            unknown = choice == "unknown",
            elapsedMs = choice == "slow" ? 9000 : 100,
            localDate = "2026-10-12",
            tzOffsetMinutes = -720
        };
        using var answer = await fixture.Client.PostAsJsonAsync($"/api/vocabulary/questions/{id}/answer", body); var result = await DataAsync(answer); Assert.Equal(rating, result.GetProperty("rating").GetString());
        var scored = await fixture.FingerprintAsync();
        using var repeat = await fixture.Client.PostAsJsonAsync($"/api/vocabulary/questions/{id}/answer", body); var first = await DataAsync(repeat);
        Assert.Equal(scored, await fixture.FingerprintAsync());
        foreach (var property in new[] { "questionId", "result", "correctOptionId", "rating" }) Assert.Equal(result.GetProperty(property).GetRawText(), first.GetProperty(property).GetRawText());
        // PostgreSQL timestamps persist microseconds, while the first in-process result can contain 100ns ticks.
        var dueDifference = Math.Abs((result.GetProperty("dueAt").GetDateTimeOffset() - first.GetProperty("dueAt").GetDateTimeOffset()).Ticks);
        output.WriteLine("First dueAt={0}; persisted readback={1}; difference={2} 100ns ticks.", result.GetProperty("dueAt").GetString(), first.GetProperty("dueAt").GetString(), dueDifference);
        Assert.InRange(dueDifference, 0, 9);
        Assert.Equal(planFacts, await fixture.PlanFactsAsync()); Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM vocab_plan_day"));
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_attempt")); Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_review_log"));
        Assert.Equal("5", await fixture.ScalarAsync("SELECT reps FROM vocab_memory_card"));
        Assert.Equal("True", await fixture.ScalarAsync("SELECT a.answered_at=q.answered_at AND a.answered_at=l.reviewed_at FROM vocab_attempt a JOIN vocab_issued_question q ON q.id=a.issued_question_id CROSS JOIN vocab_review_log l"));
        Assert.Equal(old.ToString(), await fixture.ScalarAsync("SELECT first_learned_plan_id FROM vocab_memory_card"));
        Assert.Equal("2026-10-11", await fixture.ScalarAsync("SELECT local_date::text FROM vocab_attempt")); Assert.Equal("True", await fixture.ScalarAsync($"SELECT plan_id IS NULL FROM vocab_issued_question WHERE id='{id}'"));
        Assert.Equal(choice is "wrong" or "unknown" ? "2|3" : "2|2", await fixture.ScalarAsync("SELECT state_before || '|' || state_after FROM vocab_review_log"));
        if (choice is "wrong" or "unknown")
        {
            await using var context = fixture.Context();
            var stats = await new VocabularyErrorProneService(new VocabularyErrorProneRepository(context), fixture.Memory(context),
                Options.Create(new VocabularyErrorProneOptions { MinimumAttempts = 1 }), TimeProvider.System).GetAsync(fixture.StudentId);
            var item = Assert.Single(stats!.Items); Assert.Equal(1, item.AttemptCount); Assert.Equal(1, item.ErrorCount); Assert.Equal(1, item.RecordedForgetCount);
            Assert.True(item.HistoryInsufficient); Assert.Null(item.ForgetCount); Assert.NotNull(item.StateCoverageStart); Assert.Equal(0, item.UnknownStateLogCount);
        }
    }

    [Fact]
    public async Task ConcurrentFreeAnswersPersistSingleAttemptAndSingleStateLog()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); await fixture.CardAsync(); var q = await fixture.QuestionAsync(null, answered: false, issued: DateTimeOffset.UtcNow); var facts = await fixture.PlanFactsAsync();
        await using var a = fixture.Context(); await using var b = fixture.Context();
        var results = await Task.WhenAll(fixture.Service(a).AnswerAsync(q.Id, fixture.StudentId, null, true, 100, FreeReviewFixture.Day), fixture.Service(b).AnswerAsync(q.Id, fixture.StudentId, null, true, 100, FreeReviewFixture.Day));
        Assert.Equal(results[0].Rating, results[1].Rating); Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_attempt"));
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_review_log")); Assert.Equal("5", await fixture.ScalarAsync("SELECT reps FROM vocab_memory_card"));
        Assert.Equal("2|3", await fixture.ScalarAsync("SELECT state_before || '|' || state_after FROM vocab_review_log")); Assert.Equal(facts, await fixture.PlanFactsAsync());
    }

    [Theory]
    [InlineData(503, false)]
    [InlineData(429, false)]
    [InlineData(200, true)]
    public async Task CatalogFailuresAndTimeoutDoNotWrite(int status, bool timeout)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); await fixture.CardAsync(); await fixture.QuestionAsync(null);
        fixture.CatalogStatus = status; if (timeout) fixture.CatalogDelay = TimeSpan.FromSeconds(2);
        await fixture.StartHttpAsync(); var before = await fixture.FingerprintAsync();
        using var next = await fixture.Client.PostAsJsonAsync(fixture.Next(), new { }); await ErrorAsync(next, HttpStatusCode.ServiceUnavailable, "VOCAB_CATALOG_UNAVAILABLE");
        Assert.Equal(before, await fixture.FingerprintAsync());
    }

    [Fact]
    public async Task ExpiredOtherStudentAndForeignOptionHaveNoAnswerWrites()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); var q = await fixture.QuestionAsync(null, answered: false, issued: DateTimeOffset.UtcNow); await fixture.StartHttpAsync();
        var before = await fixture.FingerprintAsync();
        using var foreign = await fixture.Client.PostAsJsonAsync($"/api/vocabulary/questions/{q.Id}/answer", Answer(Guid.NewGuid(), q.CorrectOptionId)); await ErrorAsync(foreign, HttpStatusCode.NotFound, "VOCAB_QUESTION_NOT_FOUND");
        using var invalid = await fixture.Client.PostAsJsonAsync($"/api/vocabulary/questions/{q.Id}/answer", Answer(fixture.StudentId, Guid.NewGuid())); await ErrorAsync(invalid, HttpStatusCode.BadRequest, "VOCAB_OPTION_INVALID");
        Assert.Equal(before, await fixture.FingerprintAsync());
        await fixture.ExecuteAsync($"UPDATE vocab_issued_question SET expires_at=now()-interval '1 second' WHERE id='{q.Id}'"); before = await fixture.FingerprintAsync();
        using var expired = await fixture.Client.PostAsJsonAsync($"/api/vocabulary/questions/{q.Id}/answer", Answer(fixture.StudentId, q.CorrectOptionId)); await ErrorAsync(expired, HttpStatusCode.Gone, "VOCAB_QUESTION_EXPIRED");
        Assert.Equal(before, await fixture.FingerprintAsync());
    }

    [Fact]
    public async Task CancellationBeforeWritingAndAfterAttemptRespectSeparateTransactions()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); await fixture.CardAsync(); await fixture.QuestionAsync(null); fixture.CatalogDelay = TimeSpan.FromSeconds(2); await fixture.StartHttpAsync();
        var before = await fixture.FingerprintAsync();
        await using (var context = fixture.Context())
        {
            using var token = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service(context).GetNextFreeReviewAsync(fixture.StudentId, token.Token));
        }
        Assert.Equal(before, await fixture.FingerprintAsync());
        var q = await fixture.QuestionAsync(null, answered: false, issued: DateTimeOffset.UtcNow);
        before = await fixture.FingerprintAsync();
        await using (var context = fixture.Context())
        {
            using var token = new CancellationTokenSource(); token.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service(context).AnswerAsync(q.Id, fixture.StudentId, null, true, 100, FreeReviewFixture.Day, token.Token));
        }
        Assert.Equal(before, await fixture.FingerprintAsync());
        await using (var context = fixture.Context())
        {
            using var token = new CancellationTokenSource(); var unit = new CancelAfterSave(new UnitOfWork(context), token);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service(context, unit).AnswerAsync(q.Id, fixture.StudentId, null, true, 100, FreeReviewFixture.Day, token.Token));
        }
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_attempt")); Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM vocab_review_log"));
        Assert.Equal("4", await fixture.ScalarAsync("SELECT reps FROM vocab_memory_card")); Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM vocab_plan_day"));
        await using (var context = fixture.Context()) await fixture.Service(context).AnswerAsync(q.Id, fixture.StudentId, null, true, 100, FreeReviewFixture.Day);
        Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM vocab_review_log")); // Retry returns the first attempt, without inventing missing scoring history.
    }

    [Fact]
    public async Task StoppedCatalogFailsWithoutWritesAndReadonlySnapshotStillWorks()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); await fixture.CardAsync(); await fixture.QuestionAsync(null); await fixture.StartHttpAsync();
        await fixture.StopCatalogAsync(); var before = await fixture.FingerprintAsync();
        using var get = await fixture.Client.GetAsync(fixture.Reviews()); Assert.Equal(1, (await DataAsync(get)).GetProperty("allDue").GetInt32());
        using var next = await fixture.Client.PostAsJsonAsync(fixture.Next(), new { }); await ErrorAsync(next, HttpStatusCode.ServiceUnavailable, "VOCAB_CATALOG_UNAVAILABLE");
        Assert.Equal(before, await fixture.FingerprintAsync());
    }

    [Fact]
    public async Task DatabaseFailureAfterAttemptRollsBackCardAndLogOnly()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); await fixture.CardAsync();
        var q = await fixture.QuestionAsync(null, answered: false, issued: DateTimeOffset.UtcNow);
        await fixture.ExecuteAsync("ALTER TABLE vocab_review_log ADD CONSTRAINT test_reject_again CHECK (rating<>1)");
        await using (var context = fixture.Context())
        {
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => fixture.Service(context).AnswerAsync(q.Id, fixture.StudentId, null, true, 100, FreeReviewFixture.Day));
            var postgres = Assert.IsType<Npgsql.PostgresException>(error.InnerException);
            Assert.Equal("23514", postgres.SqlState);
        }
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_attempt")); Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM vocab_review_log"));
        Assert.Equal("4", await fixture.ScalarAsync("SELECT reps FROM vocab_memory_card")); Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM vocab_plan_day"));
        var before = await fixture.FingerprintAsync();
        await using (var context = fixture.Context()) await fixture.Service(context).AnswerAsync(q.Id, fixture.StudentId, null, true, 100, FreeReviewFixture.Day);
        Assert.Equal(before, await fixture.FingerprintAsync());
    }

    [Theory]
    [InlineData(-720)]
    [InlineData(840)]
    public async Task ValidTimezoneBoundsAreAcceptedWithoutWrites(int offset)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); await fixture.StartHttpAsync(); var before = await fixture.FingerprintAsync();
        using var get = await fixture.Client.GetAsync(fixture.Reviews(query: $"localDate=2026-10-11&tzOffsetMinutes={offset}")); await DataAsync(get);
        using var next = await fixture.Client.PostAsJsonAsync(fixture.Next(query: $"localDate=2026-10-11&tzOffsetMinutes={offset}"), new { });
        Assert.Equal("no-due-reviews", (await DataAsync(next)).GetProperty("reason").GetString()); Assert.Equal(before, await fixture.FingerprintAsync());
    }

    [Fact]
    public async Task BlockedStudentLookupPropagatesCancellationWithoutWriting()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); var before = await fixture.FingerprintAsync();
        await using var context = fixture.Context();
        await using var blocker = fixture.Context();
        await using var transaction = await blocker.Database.BeginTransactionAsync();
        await blocker.Database.ExecuteSqlRawAsync("LOCK TABLE student_profile IN ACCESS EXCLUSIVE MODE");
        using var token = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service(context).GetFreeReviewsAsync(fixture.StudentId, FreeReviewFixture.Day, token.Token));
        await transaction.RollbackAsync();
        Assert.Equal(1, await context.Database.SqlQueryRaw<int>("SELECT 1 AS \"Value\"").SingleAsync());
        Assert.Equal(before, await fixture.FingerprintAsync());
    }

    private sealed class CancelAfterSave(IUnitOfWork inner, CancellationTokenSource token) : IUnitOfWork
    {
        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) { var result = await inner.SaveChangesAsync(cancellationToken); token.Cancel(); return result; }
        public void DiscardChanges() => inner.DiscardChanges();
    }
    private static object Answer(Guid student, Guid? option) => new { studentId = student, optionId = option, elapsedMs = 100, localDate = "2026-10-11", tzOffsetMinutes = 0 };
    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); var json = await response.Content.ReadFromJsonAsync<JsonElement>(); Assert.True(json.GetProperty("success").GetBoolean()); return json.GetProperty("data");
    }
    private static async Task ErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode); var json = await response.Content.ReadFromJsonAsync<JsonElement>(); Assert.False(json.GetProperty("success").GetBoolean()); Assert.Equal(code, json.GetProperty("code").GetString());
    }
}
