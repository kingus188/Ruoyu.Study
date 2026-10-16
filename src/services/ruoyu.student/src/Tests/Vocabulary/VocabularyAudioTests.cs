using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyAudioTests
{
    private const string SignedUrl = "https://audio.example/file.mp3?signature=private-value";
    private const string Item = "{\"locale\":\"en-GB\",\"status\":\"ready\",\"url\":\"https://audio.example/file.mp3?signature=private-value\",\"expiresAt\":\"2026-10-17T00:00:00Z\",\"assetId\":\"private\",\"source\":\"private\",\"sourceRevision\":1}";
    private static string Envelope(string items) => "{\"success\":true,\"data\":{\"items\":[" + items + "]}}";

    public static IEnumerable<object[]> Gates()
    {
        foreach (var chinese in new[] { false, true })
        foreach (var expired in new[] { false, true })
        foreach (var answered in new[] { false, true })
        foreach (var free in new[] { false, true })
            yield return [chinese, expired, answered, free];
    }

    [Theory]
    [MemberData(nameof(Gates))]
    public async Task OwnershipAndSavedAnswerAreTheOnlyGates(bool chinese, bool expired, bool answered, bool free)
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Question.PlanId = free ? null : Guid.NewGuid();
        fixture.Question.Direction = chinese ? VocabQuestionDirection.ChineseToEnglish : VocabQuestionDirection.EnglishToChinese;
        fixture.Question.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(expired ? -10 : 10);
        fixture.Question.AnsweredAt = answered ? DateTimeOffset.UtcNow.AddMinutes(-1) : null;
        using var response = await fixture.GetAsync();
        Assert.True(response.Headers.CacheControl!.NoStore);
        if (chinese && !answered)
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("VOCAB_AUDIO_LOCKED", await CodeAsync(response));
            Assert.Equal(0, fixture.Handler.Calls);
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
    [InlineData(false)]
    [InlineData(true)]
    public async Task AbsentAndForeignQuestionsAreIndistinguishable(bool foreign)
    {
        await using var f = await Fixture.CreateAsync();
        var owner = f.Question.StudentId;
        if (foreign) f.Question.StudentId = Guid.NewGuid(); else f.Found = false;
        using var response = await f.Client.GetAsync(f.Path + "?studentId=" + owner + "&locale=en-GB");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("VOCAB_QUESTION_NOT_FOUND", await CodeAsync(response));
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal(0, f.Handler.Calls);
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
        f.Handler.Body = payload;
        using var response = await f.GetAsync();
        await AssertUnavailableAsync(response);
        Assert.DoesNotContain(SignedUrl, string.Join("", f.Logger.Messages));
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
        Assert.DoesNotContain(SignedUrl, string.Join("", f.Logger.Messages));
        f.AssertReadOnly();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NetworkAndTimeoutAreUnavailable(bool timeout)
    {
        await using var f = await Fixture.CreateAsync();
        f.Handler.Failure = timeout ? new TaskCanceledException(SignedUrl) : new HttpRequestException(SignedUrl);
        using var response = await f.GetAsync();
        await AssertUnavailableAsync(response);
        Assert.DoesNotContain(SignedUrl, string.Join("", f.Logger.Messages));
        f.AssertReadOnly();
    }

    [Fact]
    public async Task CancellationPropagatesThroughRepositoryHttpAndBody()
    {
        await using var f = await Fixture.CreateAsync();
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

    [Fact]
    public async Task RepositoryCancellationNeverCallsUpstream()
    {
        await using var f = await Fixture.CreateAsync();
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var service = new VocabularyAudioService(f.Repository.Object, new LexarborAudioSource(f.Upstream));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetAsync(f.Question.Id, f.Question.StudentId, "en-GB", canceled.Token));
        Assert.Equal(0, f.Handler.Calls);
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
        internal VocabIssuedQuestionModel Question { get; } = new() { Id = Guid.NewGuid(), StudentId = Guid.NewGuid(), PlanId = null,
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
        internal static async Task<Fixture> CreateAsync()
        {
            var f = new Fixture();
            f.Repository.Setup(x => x.FindByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .Returns((Guid id, CancellationToken ct) => { f.ReadToken = ct; ct.ThrowIfCancellationRequested(); return Task.FromResult(f.Found ? f.Question : null); });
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
        internal void AssertReadOnly()
        {
            Repository.Verify(x => x.FindByIdAsync(Question.Id, It.IsAny<CancellationToken>()), Times.Once);
            Repository.VerifyNoOtherCalls();
        }
        public async ValueTask DisposeAsync() { Client.Dispose(); _upstream.Dispose(); await _app.DisposeAsync(); }
    }
}
