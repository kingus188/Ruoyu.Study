using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyAudioTests
{
    private const string AnswerCanary = "answer-canary";
    private const string SignedUrl = "https://audio.example/file.mp3?signature=private-value";
    private const string Item = "{\"locale\":\"en-GB\",\"status\":\"ready\",\"url\":\"https://audio.example/file.mp3?signature=private-value\",\"expiresAt\":\"2026-10-17T00:00:00Z\",\"assetId\":\"private\",\"source\":\"private\",\"sourceRevision\":1}";
    private static string Envelope(string items) => "{\"success\":true,\"data\":{\"items\":[" + items + "]}}";

    public static IEnumerable<object[]> Gates()
    {
        foreach (var direction in Enum.GetValues<VocabQuestionDirection>())
        foreach (var expired in new[] { false, true })
        foreach (var answered in new[] { false, true })
        foreach (var free in new[] { false, true })
            yield return [direction, expired, answered, free];
    }

    [Theory]
    [MemberData(nameof(Gates))]
    public async Task OwnershipAndSavedAnswerAreTheOnlyGates(VocabQuestionDirection direction, bool expired, bool answered, bool free)
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Question.PlanId = free ? null : Guid.NewGuid();
        fixture.Question.Direction = direction;
        fixture.Question.AnswerWord = direction is VocabQuestionDirection.FillLetters or VocabQuestionDirection.FormFill ? AnswerCanary : null;
        fixture.Question.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(expired ? -10 : 10);
        fixture.Question.AnsweredAt = answered ? DateTimeOffset.UtcNow.AddMinutes(-1) : null;
        using var response = await fixture.GetAsync();
        Assert.True(response.Headers.CacheControl!.NoStore);
        if (direction is not (VocabQuestionDirection.EnglishToChinese or VocabQuestionDirection.RelationChoice) && !answered)
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("VOCAB_AUDIO_LOCKED", await CodeAsync(response));
            Assert.Equal(0, fixture.Handler.Calls);
            await AssertNoLeaksAsync(fixture, response);
        }
        else
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var data = body.RootElement.GetProperty("data");
            Assert.Equal(new[] { "expiresAt", "locale", "status", "url" }, data.EnumerateObject().Select(p => p.Name).Order().ToArray());
            Assert.Equal(SignedUrl, data.GetProperty("url").GetString());
            Assert.Equal("ready", data.GetProperty("status").GetString());
            Assert.Equal("en-GB", data.GetProperty("locale").GetString());
            Assert.Equal(DateTimeOffset.Parse("2026-10-17T00:00:00Z"), data.GetProperty("expiresAt").GetDateTimeOffset());
            Assert.Equal(1, fixture.Handler.Calls);
            var uri = fixture.Handler.Target!;
            Assert.Contains("/api/vocabulary/word%2F%3F%20/audio", uri.AbsoluteUri);
            Assert.Contains("bookId=book%26%23%20", uri.Query);
            Assert.Contains("meaningId=meaning%2F%3F%20", uri.Query);
            Assert.Contains("locale=en-GB", uri.Query);
            Assert.Empty(fixture.Handler.Headers!);
        }
        fixture.AssertReadOnly();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task AbsentAndForeignQuestionsAreIndistinguishable(bool foreign, bool answered)
    {
        await using var f = await Fixture.CreateAsync();
        f.Question.Direction = VocabQuestionDirection.FillLetters;
        f.Question.AnswerWord = AnswerCanary;
        f.Question.AnsweredAt = answered ? DateTimeOffset.UtcNow : null;
        var owner = f.Question.StudentId;
        if (foreign) f.Question.StudentId = Guid.NewGuid(); else f.Found = false;
        using var response = await f.Client.GetAsync(f.Path + "?studentId=" + owner + "&locale=en-GB");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("VOCAB_QUESTION_NOT_FOUND", await CodeAsync(response));
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal(0, f.Handler.Calls);
        await AssertNoLeaksAsync(f, response);
        f.AssertReadOnly();
    }

    [Theory]
    [InlineData("", "VOCAB_STUDENT_ID_REQUIRED")]
    [InlineData("studentId=00000000-0000-0000-0000-000000000000&locale=en-GB", "VOCAB_STUDENT_ID_REQUIRED")]
    [InlineData("studentId=bad&locale=en-GB", "VOCAB_STUDENT_ID_REQUIRED")]
    [InlineData("studentId={id}", "VOCAB_AUDIO_LOCALE_INVALID")]
    [InlineData("studentId={id}&locale=en-gb", "VOCAB_AUDIO_LOCALE_INVALID")]
    [InlineData("studentId={id}&locale=zh-CN", "VOCAB_AUDIO_LOCALE_INVALID")]
    [InlineData("studentId={id}&locale=en-GB&locale=en-US", "VOCAB_AUDIO_LOCALE_INVALID")]
    public async Task InvalidParametersNeverReadOrCallUpstream(string query, string code)
    {
        await using var f = await Fixture.CreateAsync();
        f.Question.Direction = VocabQuestionDirection.FillLetters;
        using var response = await f.Client.GetAsync(f.Path + "?" + query.Replace("{id}", f.Question.StudentId.ToString()));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, await CodeAsync(response));
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal(0, f.Handler.Calls);
        f.Repository.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(404)]
    [InlineData(200)]
    public async Task MissingIsSuccessfulAndHasNoUrl(int status)
    {
        await using var f = await Fixture.CreateAsync();
        f.Handler.Status = status;
        f.Handler.Body = Envelope("{\"locale\":\"en-GB\",\"status\":\"missing\",\"url\":null,\"expiresAt\":null}");
        using var response = await f.GetAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = body.RootElement.GetProperty("data");
        Assert.Equal("missing", data.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("url").ValueKind);
        Assert.Equal(JsonValueKind.Null, data.GetProperty("expiresAt").ValueKind);
        f.AssertReadOnly();
    }

    [Fact]
    public async Task StaleAndAmericanLocaleArePreserved()
    {
        await using var f = await Fixture.CreateAsync();
        f.Handler.Body = Envelope(Item.Replace("ready", "stale").Replace("en-GB", "en-US"));
        using var response = await f.GetAsync("en-US");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"status\":\"stale\"", await response.Content.ReadAsStringAsync());
        Assert.EndsWith("locale=en-US", f.Handler.Target!.Query);
        f.AssertReadOnly();
    }

    public static IEnumerable<object[]> InvalidBodies()
    {
        yield return ["not-json"];
        yield return ["{\"success\":false,\"message\":\"" + SignedUrl + "\"}"];
        yield return ["{\"success\":true,\"data\":null}"];
        yield return [Envelope("")];
        yield return [Envelope("null")];
        yield return [Envelope(Item + "," + Item)];
        yield return [Envelope(Item.Replace("en-GB", "en-US"))];
        yield return [Envelope(Item.Replace("ready", "unknown"))];
        yield return [Envelope(Item.Replace("\"url\":\"" + SignedUrl + "\"", "\"url\":null"))];
        yield return [Envelope(Item.Replace(SignedUrl, "file:///tmp/audio.mp3"))];
        yield return [Envelope(Item.Replace(SignedUrl, "/relative.mp3"))];
        yield return [Envelope(Item.Replace("2026-10-17T00:00:00Z", "not-a-date"))];
        yield return [Envelope(Item.Replace("2026-10-17T00:00:00Z", "2026-10-17T00:00:00+08:00"))];
        yield return [Envelope(Item.Replace("ready", "missing"))];
        yield return [Envelope(Item.Replace("2026-10-17T00:00:00Z", "2026-10-17T00:00:00"))];
        yield return [Envelope(Item.Replace("2026-10-17T00:00:00Z", "2026-10-17"))];
        yield return [Envelope(Item.Replace("\"expiresAt\":\"2026-10-17T00:00:00Z\",", ""))];
        yield return [Envelope(Item.Replace("\"status\":\"ready\"", "\"status\":123"))];
    }

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task InvalidUpstreamBodyIsFixedUnavailableWithoutLeaks(string payload)
    {
        await using var f = await Fixture.CreateAsync();
        f.Question.Direction = VocabQuestionDirection.FillLetters;
        f.Question.AnswerWord = AnswerCanary;
        f.Question.AnsweredAt = DateTimeOffset.UtcNow;
        f.Handler.Body = payload;
        using var response = await f.GetAsync();
        await AssertUnavailableAsync(response);
        await AssertNoLeaksAsync(f, response);
        f.AssertReadOnly();
    }

    [Theory]
    [InlineData(400)]
    [InlineData(422)]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(503)]
    public async Task UpstreamFailuresUseAudioSpecific503(int status)
    {
        await using var f = await Fixture.CreateAsync();
        f.Handler.Status = status;
        f.Handler.Body = SignedUrl;
        using var response = await f.GetAsync();
        await AssertUnavailableAsync(response);
        await AssertNoLeaksAsync(f, response);
        f.AssertReadOnly();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NetworkAndTimeoutAreUnavailable(bool timeout)
    {
        await using var f = await Fixture.CreateAsync();
        f.Question.Direction = VocabQuestionDirection.FillLetters;
        f.Question.AnswerWord = AnswerCanary;
        f.Question.AnsweredAt = DateTimeOffset.UtcNow;
        f.Handler.Failure = timeout ? new TaskCanceledException(SignedUrl) : new HttpRequestException(SignedUrl);
        using var response = await f.GetAsync();
        await AssertUnavailableAsync(response);
        await AssertNoLeaksAsync(f, response);
        f.AssertReadOnly();
    }

    [Theory]
    [InlineData(VocabQuestionDirection.EnglishToChinese)]
    [InlineData(VocabQuestionDirection.FillLetters)]
    public async Task CancellationPropagatesThroughRepositoryHttpAndBody(VocabQuestionDirection direction)
    {
        await using var f = await Fixture.CreateAsync();
        f.Question.Direction = direction;
        f.Question.AnsweredAt = DateTimeOffset.UtcNow;
        using var cancellation = new CancellationTokenSource();
        f.Handler.OnRequest = token => { Assert.True(token.CanBeCanceled); cancellation.Cancel(); token.ThrowIfCancellationRequested(); };
        var service = new VocabularyAudioService(f.Repository.Object, new LexarborAudioSource(f.Upstream));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetAsync(f.Question.Id, f.Question.StudentId, "en-GB", cancellation.Token));
        Assert.Equal(cancellation.Token, f.ReadToken);
        f.AssertReadOnly();
        f.Handler.OnRequest = null;
        using var bodyCancellation = new CancellationTokenSource();
        f.Handler.Content = new CancellingContent(bodyCancellation);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => f.Upstream.GetAudioAsync("w", "b", "m", "en-GB", bodyCancellation.Token));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-url")]
    [InlineData("file:///tmp/catalog")]
    public async Task MissingOrInvalidConfigurationIsUnavailable(string baseUrl)
    {
        var handler = new Handler();
        using var http = new HttpClient(handler);
        var client = new LexarborClient(http, Options.Create(new LexarborOptions { BaseUrl = baseUrl }));
        var error = await Assert.ThrowsAsync<LexarborCatalogException>(() => client.GetAudioAsync("w", "b", "m", "en-GB"));
        Assert.Equal("VOCAB_AUDIO_UNAVAILABLE", error.ErrorCode);
        Assert.Equal("Pronunciation is temporarily unavailable.", error.Message);
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData(VocabQuestionDirection.EnglishToChinese)]
    [InlineData(VocabQuestionDirection.FillLetters)]
    public async Task RepositoryCancellationNeverCallsUpstream(VocabQuestionDirection direction)
    {
        await using var f = await Fixture.CreateAsync();
        f.Question.Direction = direction;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var service = new VocabularyAudioService(f.Repository.Object, new LexarborAudioSource(f.Upstream));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetAsync(f.Question.Id, f.Question.StudentId, "en-GB", canceled.Token));
        Assert.Equal(0, f.Handler.Calls);
    }

    [Theory]
    [InlineData(VocabAttemptResult.Correct, false)]
    [InlineData(VocabAttemptResult.Wrong, false)]
    [InlineData(VocabAttemptResult.Unknown, false)]
    [InlineData(VocabAttemptResult.Correct, true)]
    [InlineData(VocabAttemptResult.Wrong, true)]
    [InlineData(VocabAttemptResult.Unknown, true)]
    public async Task PersistedFillLettersAnswersUnlockWithoutChangingDatabase(VocabAttemptResult result, bool free)
    {
        await using var database = await FreeReviewFixture.CreateAsync();
        var question = await SeedFillLettersAsync(database, free);
        await using (var context = database.Context())
        {
            var answer = await database.Service(context).AnswerAsync(question.Id, question.StudentId, null,
                result == VocabAttemptResult.Unknown, 100, FreeReviewFixture.Day,
                letters: result == VocabAttemptResult.Unknown ? null : [result == VocabAttemptResult.Correct ? "p" : "z", "o", "e"]);
            Assert.Equal(result, answer.Result);
        }
        await using var f = await Fixture.CreateAsync(question, (id, token) => ReadQuestionAsync(database, id, token));
        var before = await database.FingerprintAsync();
        using var response = await f.GetAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = body.RootElement.GetProperty("data");
        Assert.Equal(new[] { "expiresAt", "locale", "status", "url" }, data.EnumerateObject().Select(x => x.Name).Order().ToArray());
        Assert.Equal(SignedUrl, data.GetProperty("url").GetString());
        Assert.Equal(1, f.Handler.Calls);
        Assert.Contains("word%2F%3F%20/audio", f.Handler.Target!.AbsoluteUri);
        Assert.Contains("bookId=book%26%23%20", f.Handler.Target.Query);
        Assert.Contains("meaningId=meaning%2F%3F%20", f.Handler.Target.Query);
        Assert.DoesNotContain(question.AnswerWord!, await response.Content.ReadAsStringAsync());
        Assert.Equal(before, await database.FingerprintAsync());
        f.AssertReadOnly();
    }

    [Fact]
    public async Task ConcurrentAudioReadStaysLockedUntilAnswerCommitThenCanRetry()
    {
        await using var database = await FreeReviewFixture.CreateAsync();
        var question = await SeedFillLettersAsync(database, free: true);
        await using var f = await Fixture.CreateAsync(question, (id, token) => ReadQuestionAsync(database, id, token));
        await using var context = database.Context();
        var unit = new PausingFirstSave(new UnitOfWork(context));
        var answer = database.Service(context, unit).AnswerAsync(question.Id, question.StudentId, null, true, 100, FreeReviewFixture.Day);
        try
        {
            await unit.BeforeCommit.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var before = await database.FingerprintAsync();
            using var pending = await f.GetAsync();
            Assert.Equal(HttpStatusCode.Conflict, pending.StatusCode);
            Assert.Equal("VOCAB_AUDIO_LOCKED", await CodeAsync(pending));
            Assert.True(pending.Headers.CacheControl!.NoStore);
            Assert.Equal(0, f.Handler.Calls);
            Assert.Equal(before, await database.FingerprintAsync());
        }
        finally { unit.Continue.TrySetResult(); }
        await answer.WaitAsync(TimeSpan.FromSeconds(10));
        var committed = await database.FingerprintAsync();
        using var unlocked = await f.GetAsync();
        Assert.Equal(HttpStatusCode.OK, unlocked.StatusCode);
        Assert.Equal(1, f.Handler.Calls);
        Assert.Equal(committed, await database.FingerprintAsync());
        f.AssertReadOnly(reads: 2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RolledBackAnswerKeepsAudioLocked(bool cancellation)
    {
        await using var database = await FreeReviewFixture.CreateAsync();
        var question = await SeedFillLettersAsync(database, free: false);
        using var source = new CancellationTokenSource();
        await using (var context = database.Context())
        {
            if (cancellation)
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => database.Service(context,
                    new CancelAfterSave(new UnitOfWork(context), source)).AnswerAsync(question.Id, question.StudentId,
                    null, false, 100, FreeReviewFixture.Day, source.Token, ["p", "o", "e"]));
            else
            {
                await database.ExecuteAsync("ALTER TABLE vocab_review_log ADD CONSTRAINT test_reject_scoring CHECK (false)");
                await Assert.ThrowsAsync<DbUpdateException>(() => database.Service(context).AnswerAsync(question.Id,
                    question.StudentId, null, false, 100, FreeReviewFixture.Day, letters: ["p", "o", "e"]));
            }
        }
        Assert.Equal("0", await database.ScalarAsync("SELECT count(*) FROM vocab_attempt"));
        Assert.Equal("0", await database.ScalarAsync("SELECT count(*) FROM vocab_issued_question WHERE answered_at IS NOT NULL"));
        Assert.Equal("0", await database.ScalarAsync("SELECT count(*) FROM vocab_memory_card"));
        Assert.Equal("0", await database.ScalarAsync("SELECT count(*) FROM vocab_review_log"));
        Assert.Equal("0", await database.ScalarAsync("SELECT count(*) FROM vocab_plan_day"));
        await using var f = await Fixture.CreateAsync(question, (id, token) => ReadQuestionAsync(database, id, token));
        var before = await database.FingerprintAsync();
        using var response = await f.GetAsync();
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("VOCAB_AUDIO_LOCKED", await CodeAsync(response));
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal(0, f.Handler.Calls);
        Assert.Equal(before, await database.FingerprintAsync());
        f.AssertReadOnly();
    }

    private sealed class PausingFirstSave(IUnitOfWork inner) : IUnitOfWork
    {
        internal TaskCompletionSource BeforeCommit { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Continue { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _first = true;
        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (_first)
            {
                _first = false;
                BeforeCommit.TrySetResult();
                await Continue.Task.WaitAsync(cancellationToken);
            }
            return await inner.SaveChangesAsync(cancellationToken);
        }
        public Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken = default) =>
            inner.InTransactionAsync(work, cancellationToken);
        public void DiscardChanges() => inner.DiscardChanges();
    }

    private sealed class CancelAfterSave(IUnitOfWork inner, CancellationTokenSource source) : IUnitOfWork
    {
        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            var count = await inner.SaveChangesAsync(cancellationToken);
            source.Cancel();
            return count;
        }
        public Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken = default) =>
            inner.InTransactionAsync(work, cancellationToken);
        public void DiscardChanges() => inner.DiscardChanges();
    }

    private static async Task<VocabIssuedQuestionModel> SeedFillLettersAsync(FreeReviewFixture database, bool free)
    {
        var now = DateTimeOffset.UtcNow;
        var question = new VocabIssuedQuestionModel
        {
            Id = Guid.NewGuid(), StudentId = database.StudentId, PlanId = free ? null : await database.PlanAsync(VocabPlanStatus.Active),
            Kind = VocabQuestionKind.Review, WordKey = "explode", MeaningKey = "meaning", WordId = "word/? ",
            BookId = "book&# ", MeaningId = "meaning/? ", Direction = VocabQuestionDirection.FillLetters,
            Prompt = "meaning", AnswerWord = "explode", LetterPattern = ["e", "x", null, "l", null, "d", null],
            IssuedAt = now, ExpiresAt = now.AddMinutes(30),
        };
        await using var context = database.Context();
        await new VocabIssuedQuestionRepository(context).AddRangeAsync([question]);
        await context.SaveChangesAsync();
        return question;
    }

    private static async Task<VocabIssuedQuestionModel?> ReadQuestionAsync(FreeReviewFixture database, Guid id, CancellationToken token)
    {
        await using var context = database.Context();
        return await new VocabIssuedQuestionRepository(context).FindByIdAsync(id, token);
    }

    private static async Task AssertNoLeaksAsync(Fixture fixture, HttpResponseMessage response)
    {
        var output = await response.Content.ReadAsStringAsync() + string.Join("", fixture.Logger.Messages);
        Assert.DoesNotContain(SignedUrl, output);
        Assert.DoesNotContain(AnswerCanary, output);
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage r)
    {
        using var body = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("code").GetString();
    }
    private static async Task AssertUnavailableAsync(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
        Assert.Equal("VOCAB_AUDIO_UNAVAILABLE", await CodeAsync(r));
        Assert.True(r.Headers.CacheControl!.NoStore);
        var text = await r.Content.ReadAsStringAsync();
        Assert.Contains("Pronunciation is temporarily unavailable.", text);
        Assert.DoesNotContain(SignedUrl, text);
    }

    private sealed class Handler : HttpMessageHandler
    {
        internal int Status = 200;
        internal string Body = Envelope(Item);
        internal Exception? Failure;
        internal Action<CancellationToken>? OnRequest;
        internal HttpContent? Content;
        internal int Calls;
        internal Uri? Target;
        internal string[]? Headers;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++; Target = request.RequestUri; Headers = request.Headers.Select(h => h.Key).ToArray();
            OnRequest?.Invoke(ct);
            if (Failure is not null) throw Failure;
            return Task.FromResult(new HttpResponseMessage((HttpStatusCode)Status) { Content = Content ?? new StringContent(Body) });
        }
    }
    private sealed class CancellingContent(CancellationTokenSource cancellation) : HttpContent
    {
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => throw new NotSupportedException();
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken token)
        {
            cancellation.Cancel();
            token.ThrowIfCancellationRequested();
            throw new OperationCanceledException(cancellation.Token);
        }
    }
    private sealed class CaptureLogger : ILogger<LexarborClient>
    {
        internal List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, error) + error);
    }
    private sealed class Fixture : IAsyncDisposable
    {
        internal Mock<IVocabIssuedQuestionRepository> Repository { get; } = new(MockBehavior.Strict);
        internal VocabIssuedQuestionModel Question { get; private set; } = new() { Id = Guid.NewGuid(), StudentId = Guid.NewGuid(), PlanId = null,
            Kind = VocabQuestionKind.Review, Direction = VocabQuestionDirection.EnglishToChinese,
            WordId = "word/? ", BookId = "book&# ", MeaningId = "meaning/? " };
        internal bool Found = true;
        internal CancellationToken ReadToken;
        internal Handler Handler { get; } = new();
        internal CaptureLogger Logger { get; } = new();
        internal LexarborClient Upstream { get; private set; } = null!;
        internal HttpClient Client { get; private set; } = null!;
        private HttpClient _upstream = null!;
        private WebApplication _app = null!;
        internal string Path => "/api/vocabulary/questions/" + Question.Id + "/audio";
        internal Task<HttpResponseMessage> GetAsync(string locale = "en-GB") => Client.GetAsync(Path + "?studentId=" + Question.StudentId + "&locale=" + locale);
        internal static async Task<Fixture> CreateAsync(VocabIssuedQuestionModel? question = null,
            Func<Guid, CancellationToken, Task<VocabIssuedQuestionModel?>>? reader = null)
        {
            var f = new Fixture();
            if (question is not null) f.Question = question;
            f.Repository.Setup(x => x.FindByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .Returns((Guid id, CancellationToken ct) => { f.ReadToken = ct; ct.ThrowIfCancellationRequested(); return reader is not null ? reader(id, ct) : Task.FromResult(f.Found ? f.Question : null); });
            f._upstream = new HttpClient(f.Handler);
            f.Upstream = new LexarborClient(f._upstream, Options.Create(new LexarborOptions { BaseUrl = "http://lexarbor.example" }), f.Logger);
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production", ContentRootPath = System.IO.Path.GetTempPath() });
            builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
            builder.Services.AddSingleton(f.Repository.Object);
            builder.Services.AddSingleton<ILexarborClient>(f.Upstream);
            builder.Services.AddScoped<IVocabularyAudioSource, LexarborAudioSource>();
            builder.Services.AddScoped<VocabularyAudioService>();
            builder.Services.AddScoped<VocabularyLearningService>();
            f._app = builder.Build();
            f._app.MapVocabularyLearningHttpEndpoints();
            await f._app.StartAsync();
            var address = f._app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            f.Client = new HttpClient { BaseAddress = new Uri(address) };
            return f;
        }
        internal void AssertReadOnly(int reads = 1)
        {
            Repository.Verify(x => x.FindByIdAsync(Question.Id, It.IsAny<CancellationToken>()), Times.Exactly(reads));
            Repository.VerifyNoOtherCalls();
        }
        public async ValueTask DisposeAsync() { Client.Dispose(); _upstream.Dispose(); await _app.DisposeAsync(); }
    }
}
