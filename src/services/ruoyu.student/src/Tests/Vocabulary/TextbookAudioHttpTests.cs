using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Service;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class TextbookAudioHttpTests
{
    private const string Student = "11111111-1111-1111-1111-111111111111";
    private const string List = "/api/textbook-audio/books/book/units/unit/tracks";
    private const string Playback = List + "/track/playback";
    private const string Link = "https://audio.example.test/private-signature";
    private static string Page => "{\"items\":[{\"id\":\"track\",\"bookId\":\"book\",\"unitId\":\"unit\",\"title\":\"Listening\",\"displayOrder\":0,\"durationSeconds\":1.25,\"version\":\"v1\",\"objectKey\":\"private\"}],\"totalCount\":1,\"totalPage\":1,\"url\":\"private\"}";
    private static string Play => "{\"trackId\":\"track\",\"url\":\"" + Link + "\",\"expiresAt\":\"2026-10-18T16:00:00Z\",\"objectKey\":\"private\"}";
    private static string Query(string path) => path + "?studentId=" + Student;

    [Fact]
    public async Task AudioOnlyCatalogAndPlaybackUseOnlyAnonymousReadRequestsAsync()
    {
        await using var f = await Fixture.CreateAsync();
        f.Handler.Body = Page;
        using var list = await f.Client.GetAsync(Query(List));
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var data = JsonNode.Parse(await list.Content.ReadAsStringAsync())!["data"]!;
        Assert.Equal(new[] { "items", "totalCount", "totalPage" }, data.AsObject().Select(x => x.Key));
        Assert.Equal(new[] { "id", "bookId", "unitId", "title", "displayOrder", "durationSeconds", "version" }, data["items"]![0]!.AsObject().Select(x => x.Key));
        Assert.DoesNotContain("objectKey", data.ToJsonString());
        f.Handler.Body = Play;
        using var play = await f.Client.GetAsync(Query(Playback));
        Assert.Equal(HttpStatusCode.OK, play.StatusCode);
        Assert.Equal("no-store", play.Headers.CacheControl!.ToString());
        Assert.Equal(new[] { "trackId", "url", "expiresAt" }, JsonNode.Parse(await play.Content.ReadAsStringAsync())!["data"]!.AsObject().Select(x => x.Key));
        Assert.Equal(new[] { "/api/vocabulary-books/book/units/unit/audio-tracks?page=1&size=20", "/api/vocabulary-books/book/units/unit/audio-tracks/track/playback" }, f.Handler.Paths);
        Assert.False(f.Handler.HasCredentials);
        Assert.DoesNotContain(f.Logger.Messages, message => message.Contains(Link) || message.Contains("objectKey"));
        // Only the Lexarbor client is registered: no plan service, database, learning writer or media client exists.
    }

    [Theory]
    [InlineData(1, 20, 0, 0)]
    [InlineData(2, 1, 1, 1)]
    [InlineData(2147483647, 100, 1, 1)]
    public async Task EmptyAndPastEndPagesAreRealSuccessfulPagesAsync(int page, int size, int count, int pages)
    {
        await using var f = await Fixture.CreateAsync();
        f.Handler.Body = $"{{\"items\":[],\"totalCount\":{count},\"totalPage\":{pages}}}";
        using var response = await f.Client.GetAsync(Query(List) + $"&page={page}&size={size}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.EndsWith($"?page={page}&size={size}", f.Handler.Paths.Single());
    }

    [Theory]
    [InlineData("&page=0")]
    [InlineData("&page=-1")]
    [InlineData("&size=101")]
    [InlineData("&size=0")]
    [InlineData("&page=2147483648")]
    [InlineData("&page=1&page=1")]
    [InlineData("&page=1&Page=2")]
    [InlineData("&size=1&SIZE=1")]
    [InlineData("&studentId=11111111-1111-1111-1111-111111111111")]
    public async Task InvalidOrRepeatedQueriesNeverCallLexarborAsync(string suffix)
    {
        await using var f = await Fixture.CreateAsync();
        foreach (var path in new[] { List, Playback })
        {
            using var response = await f.Client.GetAsync(Query(path) + suffix);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("TEXTBOOK_AUDIO_INVALID_REQUEST", await response.Content.ReadAsStringAsync());
            Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        }
        Assert.Empty(f.Handler.Paths);
    }

    [Theory]
    [InlineData(404, 404, "NOT_FOUND")]
    [InlineData(422, 422, "BOOK_DISABLED")]
    [InlineData(429, 429, "RATE_LIMITED")]
    [InlineData(503, 503, "UNAVAILABLE")]
    [InlineData(500, 503, "UNAVAILABLE")]
    [InlineData(400, 503, "UNAVAILABLE")]
    [InlineData(201, 503, "UNAVAILABLE")]
    public async Task StatusesRemainDistinctAndNeverExposeUpstreamErrorsAsync(int upstream, int expected, string code)
    {
        await using var f = await Fixture.CreateAsync(); f.Handler.Status = upstream; f.Handler.Body = "private provider detail"; f.Handler.RetryAfter = "7";
        foreach (var path in new[] { List, Playback })
        {
            using var response = await f.Client.GetAsync(Query(path));
            Assert.Equal(expected, (int)response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("TEXTBOOK_AUDIO_" + code, body); Assert.DoesNotContain("private", body);
            Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
            if (upstream == 429) Assert.Equal(TimeSpan.FromSeconds(7), response.Headers.RetryAfter!.Delta);
        }
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("86401")]
    [InlineData("bad")]
    [InlineData("1, 2")]
    public async Task InvalidRetryAfterIsNotForwardedAsync(string value)
    {
        await using var f = await Fixture.CreateAsync(); f.Handler.Status = 429; f.Handler.RetryAfter = value;
        using var response = await f.Client.GetAsync(Query(Playback));
        Assert.Equal((HttpStatusCode)429, response.StatusCode); Assert.Null(response.Headers.RetryAfter);
    }

    [Theory]
    [InlineData("id", "null")]
    [InlineData("id", "\" \"")]
    [InlineData("bookId", "\"other\"")]
    [InlineData("unitId", "\"other\"")]
    [InlineData("title", "null")]
    [InlineData("displayOrder", "-1")]
    [InlineData("displayOrder", "\"0\"")]
    [InlineData("durationSeconds", "0")]
    [InlineData("durationSeconds", "null")]
    [InlineData("version", "null")]
    public async Task InvalidTrackFieldsFailSafelyAsync(string field, string value)
    {
        await using var f = await Fixture.CreateAsync(); var data = JsonNode.Parse(Page)!;
        data["items"]![0]![field] = JsonNode.Parse(value); f.Handler.Body = data.ToJsonString();
        using var response = await f.Client.GetAsync(Query(List));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Theory]
    [InlineData("{\"items\":[],\"totalCount\":1,\"totalPage\":1}")]
    [InlineData("{\"items\":[],\"totalCount\":0,\"totalPage\":1}")]
    [InlineData("{\"items\":null,\"totalCount\":0,\"totalPage\":0}")]
    [InlineData("{\"items\":[],\"totalCount\":0}")]
    [InlineData("{\"items\":[],\"totalCount\":-1,\"totalPage\":0}")]
    [InlineData("private invalid JSON")]
    [InlineData("null")]
    public async Task MalformedPageIsNeverEmptySuccessAsync(string data)
    {
        await using var f = await Fixture.CreateAsync(); f.Handler.Body = data;
        using var response = await f.Client.GetAsync(Query(List)); Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("private", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("trackId", "\"other\"")]
    [InlineData("url", "\"file:///private\"")]
    [InlineData("url", "\"/relative\"")]
    [InlineData("url", "null")]
    [InlineData("expiresAt", "null")]
    [InlineData("expiresAt", "12")]
    [InlineData("expiresAt", "\"2026-10-18T16:00:00\"")]
    [InlineData("expiresAt", "\"2026-10-18T16:00:00+01:00\"")]
    [InlineData("expiresAt", "\"bad\"")]
    public async Task InvalidPlaybackNeverReturnsASignedLinkAsync(string field, string value)
    {
        await using var f = await Fixture.CreateAsync(); var data = JsonNode.Parse(Play)!; data[field] = JsonNode.Parse(value); f.Handler.Body = data.ToJsonString();
        using var response = await f.Client.GetAsync(Query(Playback));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode); Assert.DoesNotContain(Link, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task OpaqueIdsAreTrimmedAndEscapedIndividuallyAsync()
    {
        await using var f = await Fixture.CreateAsync();
        var opaque = JsonNode.Parse(Play)!; opaque["trackId"] = "track?&#"; f.Handler.Body = opaque.ToJsonString();
        using var response = await f.Client.GetAsync(Query("/api/textbook-audio/books/%20book%3F%26%23%20/units/unit%3F%26%23/tracks/track%3F%26%23/playback"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("/api/vocabulary-books/book%3F%26%23/units/unit%3F%26%23/audio-tracks/track%3F%26%23/playback", f.Handler.Paths.Single());
    }

    [Theory]
    [InlineData("send")]
    [InlineData("read")]
    [InlineData("read-io")]
    public async Task CallerCancellationPropagatesDuringSendAndReadAsync(string phase)
    {
        await using var f = await Fixture.CreateAsync(); f.Handler.Failure = phase;
        using var cts = new CancellationTokenSource();
        var task = f.Upstream.GetTextbookAudioPlaybackAsync("book", "unit", "track", cts.Token);
        await f.Handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        await f.Handler.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5)); Assert.Single(f.Handler.Paths);
    }

    [Theory]
    [InlineData("network")]
    [InlineData("timeout")]
    public async Task TransportFailuresUseOnlySafe503Async(string failure)
    {
        await using var f = await Fixture.CreateAsync(); f.Handler.Failure = failure;
        using var response = await f.Client.GetAsync(Query(Playback));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode); Assert.DoesNotContain("private", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("track/?&#", "track%2F%3F%26%23")]
    [InlineData("track%2F", "track%252F")]
    [InlineData("track%", "track%25")]
    public async Task SlashesAndLiteralPercentSequencesRemainSingleOpaqueSegmentsAsync(string id, string encoded)
    {
        await using var f = await Fixture.CreateAsync(); var play = JsonNode.Parse(Play)!; play["trackId"] = id; f.Handler.Body = play.ToJsonString();
        using var response = await f.Client.GetAsync(Query(List + "/" + encoded + "/playback"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("/api/vocabulary-books/book/units/unit/audio-tracks/" + encoded + "/playback", f.Handler.Paths.Single());
    }

    [Theory]
    [InlineData("send")]
    [InlineData("read")]
    [InlineData("read-io")]
    public async Task OperationDeadlineCoversSendAndBodyAsync(string phase)
    {
        await using var f = await Fixture.CreateAsync(TimeSpan.FromMilliseconds(500)); f.Handler.Failure = phase;
        var error = await Assert.ThrowsAsync<TextbookAudioException>(() => f.Upstream.GetTextbookAudioPlaybackAsync("book", "unit", "track"));
        Assert.Equal(503, error.Status); await f.Handler.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task EveryRequiredTrackAndPlaybackFieldIsEnforcedAsync()
    {
        await using var f = await Fixture.CreateAsync();
        foreach (var field in new[] { "id", "bookId", "unitId", "title", "displayOrder", "durationSeconds", "version" })
        {
            var page = JsonNode.Parse(Page)!; page["items"]![0]!.AsObject().Remove(field); f.Handler.Body = page.ToJsonString();
            using var response = await f.Client.GetAsync(Query(List)); Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
        foreach (var field in new[] { "trackId", "url", "expiresAt" })
        {
            var play = JsonNode.Parse(Play)!; play.AsObject().Remove(field); f.Handler.Body = play.ToJsonString();
            using var response = await f.Client.GetAsync(Query(Playback)); Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
    }

    [Fact]
    public async Task DirectClientValidationNeverCallsLexarborAsync()
    {
        await using var f = await Fixture.CreateAsync();
        foreach (var (page, size) in new[] { (0, 20), (1, 0), (1, 101) })
            Assert.Equal(400, (await Assert.ThrowsAsync<TextbookAudioException>(() => f.Upstream.GetTextbookAudioPageAsync("book", "unit", page, size))).Status);
        Assert.Equal(400, (await Assert.ThrowsAsync<TextbookAudioException>(() => f.Upstream.GetTextbookAudioPlaybackAsync("book", "unit", " "))).Status);
        Assert.Empty(f.Handler.Paths);
    }

    [Fact]
    public async Task ValidRetryAfterDateIsConvertedToBoundedSecondsAsync()
    {
        await using var f = await Fixture.CreateAsync(); f.Handler.Status = 429;
        f.Handler.RetryAfter = DateTimeOffset.UtcNow.AddHours(1).ToString("R");
        using var response = await f.Client.GetAsync(Query(Playback));
        Assert.Equal((HttpStatusCode)429, response.StatusCode); Assert.InRange(response.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 3598, 3601);
    }

    [Theory]
    [InlineData("send")]
    [InlineData("read")]
    [InlineData("read-io")]
    public async Task HttpCallerDisconnectCancelsLexarborIoAsync(string phase)
    {
        await using var f = await Fixture.CreateAsync(); f.Handler.Failure = phase; using var ct = new CancellationTokenSource();
        var task = f.Client.GetAsync(Query(Playback), ct.Token);
        await f.Handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); ct.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        await f.Handler.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5)); Assert.Single(f.Handler.Paths);
    }

    private sealed class Handler : HttpMessageHandler
    {
        internal string Body = Play;
        internal int Status = 200;
        internal string? RetryAfter;
        internal string? Failure;
        internal List<string> Paths { get; } = [];
        internal bool HasCredentials;
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Paths.Add(request.RequestUri!.PathAndQuery);
            HasCredentials |= request.Headers.Any(h => h.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
                || h.Key.Contains("Secret", StringComparison.OrdinalIgnoreCase) || h.Key.Equals("Cookie", StringComparison.OrdinalIgnoreCase));
            if (Failure == "network") throw new HttpRequestException("private");
            if (Failure == "timeout") throw new TaskCanceledException("private");
            if (Failure == "send")
            {
                Entered.TrySetResult(); try { await Task.Delay(Timeout.Infinite, ct); }
                catch (OperationCanceledException) { Cancelled.TrySetResult(); throw; }
            }
            var response = new HttpResponseMessage((HttpStatusCode)Status) { Content = Failure is "read" or "read-io" ? new StreamContent(new WaitingStream(this))
                : new StringContent("{\"success\":true,\"data\":" + Body + "}", Encoding.UTF8, "application/json") };
            if (RetryAfter is not null) response.Headers.TryAddWithoutValidation("Retry-After", RetryAfter);
            return response;
        }
    }
    private sealed class WaitingStream(Handler handler) : Stream
    {
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException(); public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            handler.Entered.TrySetResult(); try { await Task.Delay(Timeout.Infinite, ct); }
            catch (OperationCanceledException) { handler.Cancelled.TrySetResult(); if (handler.Failure == "read-io") throw new IOException("private"); throw; } return 0;
        }
        public override void Flush() => throw new NotSupportedException(); public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException(); public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
    private sealed class CaptureLogger : ILogger<LexarborClient>
    {
        internal List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, error));
    }
    private sealed class Fixture : IAsyncDisposable
    {
        private WebApplication _app = null!;
        private HttpClient _http = null!;
        internal Handler Handler { get; } = new();
        internal CaptureLogger Logger { get; } = new();
        internal HttpClient Client { get; private set; } = null!;
        internal LexarborClient Upstream { get; private set; } = null!;
        internal static async Task<Fixture> CreateAsync(TimeSpan? timeout = null)
        {
            var f = new Fixture(); f._http = new HttpClient(f.Handler) { Timeout = timeout ?? TimeSpan.FromSeconds(5) };
            f.Upstream = new LexarborClient(f._http, Options.Create(new LexarborOptions { BaseUrl = "http://lexarbor.example" }), f.Logger);
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production", ContentRootPath = Path.GetTempPath() });
            builder.Logging.ClearProviders(); builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
            builder.Services.AddSingleton<ILexarborClient>(f.Upstream);
            f._app = builder.Build(); f._app.UseTextbookAudioNoStore(); f._app.MapTextbookAudioHttpEndpoints(); await f._app.StartAsync();
            f.Client = new HttpClient { BaseAddress = new Uri(f._app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()) };
            return f;
        }
        public async ValueTask DisposeAsync() { Client.Dispose(); _http.Dispose(); await _app.DisposeAsync(); }
    }
}
