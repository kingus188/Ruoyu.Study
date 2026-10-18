using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

public sealed class TextbookAudioBoundaryTests
{
    private const string Student = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
    private const string Other = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
    private const string List = "/api/textbook-audio/books/book/units/unit/tracks";
    private const string Playback = List + "/track/playback";
    private const string Link = "https://audio.example.test/private-signature";
    private static string Page => "{\"items\":[{\"id\":\"track\",\"bookId\":\"book\",\"unitId\":\"unit\",\"title\":\"Listening\",\"displayOrder\":0,\"durationSeconds\":1.25,\"version\":\"v1\",\"objectKey\":\"private\"}],\"totalCount\":1,\"totalPage\":1,\"url\":\"private\"}";
    private static string Play => "{\"trackId\":\"track\",\"url\":\"" + Link + "\",\"expiresAt\":\"2026-10-18T16:00:00+00:00\",\"objectKey\":\"private\"}";
    private static string Query(string path) => path + "?studentId=" + Student;
    private static HttpClient Client(Factory f, bool authenticated = true)
    {
        f.AllowedStudents = [new StudentInfo { Id = Student.ToUpperInvariant(), Name = "Fixture student" }];
        var c = f.CreateClient();
        if (authenticated) c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: [new Claim("sub", "fixture-account")])));
        return c;
    }

    [Fact]
    public async Task AuthenticationAndFreshStudentLinkageApplyToEachReadAsync()
    {
        using var f = new Factory(); using var anonymous = Client(f, false); using var c = Client(f);
        foreach (var path in new[] { List, Playback })
        {
            using var noAuth = await anonymous.GetAsync(Query(path));
            Assert.Equal(HttpStatusCode.Unauthorized, noAuth.StatusCode); Assert.Equal("no-store", noAuth.Headers.CacheControl!.ToString());
            using var forbidden = await c.GetAsync(path + "?studentId=" + Other);
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode); Assert.Equal("no-store", forbidden.Headers.CacheControl!.ToString());
            Assert.Contains("STUDENT_FORBIDDEN", await forbidden.Content.ReadAsStringAsync());
        }
        Assert.Empty(f.Handler.Paths); Assert.Equal(2, f.FetcherCallCount);
        f.Handler.Body = Play;
        using var good = await c.GetAsync(Query(Playback)); Assert.Equal(HttpStatusCode.OK, good.StatusCode);
        f.AllowedStudents = [];
        using var revoked = await c.GetAsync(Query(Playback)); Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
        Assert.Single(f.Handler.Paths); Assert.Equal(4, f.FetcherCallCount);
    }

    [Fact]
    public async Task SuccessfulProjectionIsWhitelistedWithoutPlanOrCredentialsAsync()
    {
        using var f = new Factory(); using var c = Client(f); f.Handler.Body = Page;
        using var list = await c.GetAsync(Query(List) + "&ignored=secret"); Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var data = JsonNode.Parse(await list.Content.ReadAsStringAsync())!["data"]!;
        Assert.Equal(new[] { "items", "totalCount", "totalPage" }, data.AsObject().Select(x => x.Key));
        Assert.Equal(new[] { "id", "bookId", "unitId", "title", "displayOrder", "durationSeconds", "version" }, data["items"]![0]!.AsObject().Select(x => x.Key));
        f.Handler.Body = Play;
        using var play = await c.GetAsync(Query(Playback)); Assert.Equal(HttpStatusCode.OK, play.StatusCode);
        Assert.Equal(new[] { "trackId", "url", "expiresAt" }, JsonNode.Parse(await play.Content.ReadAsStringAsync())!["data"]!.AsObject().Select(x => x.Key));
        Assert.Equal("no-store", play.Headers.CacheControl!.ToString());
        Assert.Equal(new[] { List + "?studentId=" + Student + "&page=1&size=20", Playback + "?studentId=" + Student }, f.Handler.Paths);
        Assert.False(f.Handler.HasCredentials);
        Assert.NotEmpty(f.Logs.Messages);
        Assert.DoesNotContain(f.Logs.Messages, x => x.Contains(Link) || x.Contains("objectKey"));
    }

    [Fact]
    public async Task EmptyPageIsSuccessfulAndMaximumPageDoesNotOverflowAsync()
    {
        using var f = new Factory(); using var c = Client(f); f.Handler.Body = "{\"items\":[],\"totalCount\":0,\"totalPage\":0}";
        using var response = await c.GetAsync(Query(List) + "&page=2147483647&size=100"); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.EndsWith("&page=2147483647&size=100", f.Handler.Paths.Single());
    }

    [Theory]
    [InlineData("&page=0")]
    [InlineData("&page=-1")]
    [InlineData("&page=2147483648")]
    [InlineData("&size=101")]
    [InlineData("&size=0")]
    [InlineData("&page=x")]
    [InlineData("&page=1&Page=1")]
    [InlineData("&size=20&size=20")]
    [InlineData("&studentId=aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")]
    public async Task InvalidQueriesNeverReachAuthorizationOrStudentAsync(string suffix)
    {
        using var f = new Factory(); using var c = Client(f);
        foreach (var path in new[] { List, Playback })
        {
            using var response = await c.GetAsync(Query(path) + suffix); Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
            Assert.Contains("TEXTBOOK_AUDIO_INVALID_REQUEST", await response.Content.ReadAsStringAsync());
        }
        Assert.Empty(f.Handler.Paths); Assert.Equal(0, f.FetcherCallCount);
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("")]
    public async Task StudentIdMustBeASingleNonemptyGuidAsync(string student)
    {
        using var f = new Factory(); using var c = Client(f);
        using var response = await c.GetAsync(Playback + "?studentId=" + student);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.Empty(f.Handler.Paths); Assert.Equal(0, f.FetcherCallCount);
    }

    [Theory]
    [InlineData("/api/textbook-audio/books/%20/units/unit/tracks/track/playback", 400)]
    [InlineData("/api/textbook-audio/books/book/units/%20/tracks/track/playback", 400)]
    [InlineData("/api/textbook-audio/books/book/units/unit/tracks/%20/playback", 400)]
    [InlineData("/api/textbook-audio/books/book/units/unit/tracks/track/playback/unknown", 404)]
    public async Task FrameworkAndPathFailuresAreUncacheableAsync(string path, int expected)
    {
        using var f = new Factory(); using var c = Client(f);
        using var response = await c.GetAsync(Query(path)); Assert.Equal(expected, (int)response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString()); Assert.Empty(f.Handler.Paths);
    }

    [Fact]
    public async Task UnsupportedMethodAndCorsPreflightRemainUncacheableAsync()
    {
        using var f = new Factory(); using var c = Client(f);
        using var unsupported = await c.PostAsync(Query(Playback), null);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, unsupported.StatusCode); Assert.Equal("no-store", unsupported.Headers.CacheControl!.ToString());
        using var request = new HttpRequestMessage(HttpMethod.Options, Query(Playback));
        request.Headers.Add("Origin", "http://localhost:5173"); request.Headers.Add("Access-Control-Request-Method", "GET");
        using var preflight = await c.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, preflight.StatusCode); Assert.Equal("no-store", preflight.Headers.CacheControl!.ToString());
        Assert.Empty(f.Handler.Paths);
    }

    [Theory]
    [InlineData(400, 400, "INVALID_REQUEST")]
    [InlineData(404, 404, "NOT_FOUND")]
    [InlineData(422, 422, "BOOK_DISABLED")]
    [InlineData(429, 429, "RATE_LIMITED")]
    [InlineData(503, 503, "UNAVAILABLE")]
    [InlineData(500, 503, "UNAVAILABLE")]
    [InlineData(201, 503, "UNAVAILABLE")]
    public async Task StatusAndQuotaAreSafeAndDistinctAsync(int upstream, int expected, string code)
    {
        using var f = new Factory(); using var c = Client(f); f.Handler.Status = upstream; f.Handler.RetryAfter = "9"; f.Handler.Body = "private provider";
        foreach (var path in new[] { List, Playback })
        {
            using var response = await c.GetAsync(Query(path)); Assert.Equal(expected, (int)response.StatusCode);
            var body = await response.Content.ReadAsStringAsync(); Assert.Contains("TEXTBOOK_AUDIO_" + code, body); Assert.DoesNotContain("private", body);
            Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
            if (upstream == 429) Assert.Equal(TimeSpan.FromSeconds(9), response.Headers.RetryAfter!.Delta);
        }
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
    public async Task MalformedPlaybackNeverLeaksLinkAsync(string field, string value)
    {
        using var f = new Factory(); using var c = Client(f); var data = JsonNode.Parse(Play)!; data[field] = JsonNode.Parse(value); f.Handler.Body = data.ToJsonString();
        using var response = await c.GetAsync(Query(Playback)); Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain(Link, await response.Content.ReadAsStringAsync()); Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        Assert.DoesNotContain(f.Logs.Messages, x => x.Contains(Link));
    }

    [Theory]
    [InlineData("id", "null")]
    [InlineData("bookId", "\"other\"")]
    [InlineData("unitId", "\"other\"")]
    [InlineData("title", "null")]
    [InlineData("displayOrder", "-1")]
    [InlineData("displayOrder", "\"0\"")]
    [InlineData("durationSeconds", "0")]
    [InlineData("durationSeconds", "null")]
    [InlineData("version", "null")]
    public async Task MalformedListNeverReturnsEmptySuccessAsync(string field, string value)
    {
        using var f = new Factory(); using var c = Client(f); var data = JsonNode.Parse(Page)!; data["items"]![0]![field] = JsonNode.Parse(value); f.Handler.Body = data.ToJsonString();
        using var response = await c.GetAsync(Query(List)); Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Theory]
    [InlineData("network")]
    [InlineData("timeout")]
    [InlineData("malformed")]
    [InlineData("missing")]
    public async Task FailuresHaveStableSafe503Async(string failure)
    {
        using var f = new Factory(); using var c = Client(f); f.Handler.Failure = failure;
        using var response = await c.GetAsync(Query(Playback)); Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("private", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("send")]
    [InlineData("read")]
    [InlineData("read-io")]
    public async Task CancellationStopsUpstreamIoAsync(string phase)
    {
        using var f = new Factory(); using var c = Client(f); f.Handler.Failure = phase; using var ct = new CancellationTokenSource();
        var task = c.GetAsync(Query(Playback), ct.Token); await f.Handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); ct.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        await f.Handler.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5)); Assert.Single(f.Handler.Paths);
    }

    [Fact]
    public async Task OpaquePathSegmentsAreEscapedWithoutForwardingExtraQueriesAsync()
    {
        using var f = new Factory(); using var c = Client(f); var opaque = JsonNode.Parse(Play)!; opaque["trackId"] = "track?&#"; f.Handler.Body = opaque.ToJsonString();
        using var response = await c.GetAsync(Query("/api/textbook-audio/books/%20book%3F%26%23%20/units/unit%3F%26%23/tracks/track%3F%26%23/playback") + "&token=private");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("/api/textbook-audio/books/book%3F%26%23/units/unit%3F%26%23/tracks/track%3F%26%23/playback?studentId=" + Student, f.Handler.Paths.Single());
    }

    [Theory]
    [InlineData("track/?&#", "track%2F%3F%26%23")]
    [InlineData("track%2F", "track%252F")]
    [InlineData("track%", "track%25")]
    public async Task SlashesAndLiteralPercentSequencesRemainSingleOpaqueSegmentsAsync(string id, string encoded)
    {
        using var f = new Factory(); using var c = Client(f); var play = JsonNode.Parse(Play)!; play["trackId"] = id; f.Handler.Body = play.ToJsonString();
        var path = List + "/" + encoded + "/playback";
        // TestServer's ClientHandler omits RawTarget; explicitly provide the original
        // request target that Kestrel supplies, without changing the Program pipeline.
        var response = await f.Server.SendAsync(context =>
        {
            context.Request.Method = "GET";
            context.Request.Path = Microsoft.AspNetCore.Http.PathString.FromUriComponent(path);
            context.Request.QueryString = new Microsoft.AspNetCore.Http.QueryString("?studentId=" + Student);
            context.Request.Headers.Authorization = c.DefaultRequestHeaders.Authorization!.ToString();
            context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpRequestFeature>()!.RawTarget = path + "?studentId=" + Student;
        });
        Assert.Equal(200, response.Response.StatusCode);
        Assert.Equal(List + "/" + encoded + "/playback?studentId=" + Student, f.Handler.Paths.Single());
    }

    [Theory]
    [InlineData("send")]
    [InlineData("read")]
    [InlineData("read-io")]
    public async Task OperationDeadlineCoversSendAndBodyAsync(string phase)
    {
        using var f = new Factory { Timeout = TimeSpan.FromMilliseconds(500) }; using var c = Client(f); f.Handler.Failure = phase;
        using var response = await c.GetAsync(Query(Playback)); Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        await f.Handler.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5)); Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
    }

    [Fact]
    public async Task EveryRequiredTrackAndPlaybackFieldIsEnforcedAsync()
    {
        using var f = new Factory(); using var c = Client(f);
        foreach (var field in new[] { "id", "bookId", "unitId", "title", "displayOrder", "durationSeconds", "version" })
        {
            var page = JsonNode.Parse(Page)!; page["items"]![0]!.AsObject().Remove(field); f.Handler.Body = page.ToJsonString();
            using var response = await c.GetAsync(Query(List)); Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
        foreach (var field in new[] { "trackId", "url", "expiresAt" })
        {
            var play = JsonNode.Parse(Play)!; play.AsObject().Remove(field); f.Handler.Body = play.ToJsonString();
            using var response = await c.GetAsync(Query(Playback)); Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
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
        using var f = new Factory(); using var c = Client(f); f.Handler.Status = 429; f.Handler.RetryAfter = value;
        using var response = await c.GetAsync(Query(Playback)); Assert.Equal((HttpStatusCode)429, response.StatusCode); Assert.Null(response.Headers.RetryAfter);
    }

    [Fact]
    public async Task ValidRetryAfterDateIsConvertedToBoundedSecondsAsync()
    {
        using var f = new Factory(); using var c = Client(f); f.Handler.Status = 429;
        f.Handler.RetryAfter = DateTimeOffset.UtcNow.AddHours(1).ToString("R");
        using var response = await c.GetAsync(Query(Playback));
        Assert.Equal((HttpStatusCode)429, response.StatusCode); Assert.InRange(response.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 3598, 3601);
    }

    [Fact]
    public async Task LinkageDependencyFailureDeniesWithoutLeakingDetailsOrCallingStudentAsync()
    {
        using var f = new Factory(); using var c = Client(f); f.StudentFetcherException = new HttpRequestException(Link);
        using var response = await c.GetAsync(Query(Playback)); Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("STUDENT_FORBIDDEN", await response.Content.ReadAsStringAsync()); Assert.Empty(f.Handler.Paths);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString()); Assert.DoesNotContain(f.Logs.Messages, x => x.Contains(Link));
    }

    [Fact]
    public async Task CallerCancellationWinsWhenBodyStreamReportsIOExceptionAsync()
    {
        using var f = new Factory(); using var c = Client(f); f.Handler.Failure = "read-io";
        using var scope = f.Services.CreateScope(); using var ct = new CancellationTokenSource();
        var proxy = scope.ServiceProvider.GetRequiredService<WebApi.Services.StudentTextbookAudioProxyService>();
        var task = proxy.GetAsync(new Microsoft.AspNetCore.Http.DefaultHttpContext(), "book", "unit", "track", Student, 1, 20, ct.Token);
        await f.Handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); ct.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        await f.Handler.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5)); Assert.Single(f.Handler.Paths);
    }

    private sealed class Factory : CustomWebApplicationFactory
    {
        internal TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(5);
        internal Handler Handler { get; } = new(); internal CaptureLogs Logs { get; } = new();
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<Serilog.Core.ILogEventSink>(Logs);
                services.AddHttpClient("StudentTextbookAudio").ConfigureHttpClient(client => client.Timeout = Timeout).ConfigurePrimaryHttpMessageHandler(() => Handler);
            });
        }
    }
    private sealed class CaptureLogs : Serilog.Core.ILogEventSink
    {
        internal System.Collections.Concurrent.ConcurrentQueue<string> Messages { get; } = new();
        public void Emit(Serilog.Events.LogEvent item) => Messages.Enqueue(item.RenderMessage() + item.Exception);
    }
    private sealed class Handler : HttpMessageHandler
    {
        internal string Body = Play; internal int Status = 200; internal string? RetryAfter; internal string? Failure;
        internal bool HasCredentials; internal List<string> Paths { get; } = [];
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Paths.Add(request.RequestUri!.PathAndQuery); HasCredentials |= request.Headers.Any(h => h.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
                || h.Key.Equals("Cookie", StringComparison.OrdinalIgnoreCase) || h.Key.Contains("Secret", StringComparison.OrdinalIgnoreCase));
            if (Failure == "network") throw new HttpRequestException("private"); if (Failure == "timeout") throw new TaskCanceledException("private");
            if (Failure == "send") { Entered.TrySetResult(); try { await Task.Delay(Timeout.Infinite, ct); } catch (OperationCanceledException) { Cancelled.TrySetResult(); throw; } }
            var text = Failure == "malformed" ? "private JSON" : Failure == "missing" ? "{}" : "{\"success\":true,\"data\":" + Body + "}";
            var response = new HttpResponseMessage((HttpStatusCode)Status) { Content = Failure is "read" or "read-io" ? new StreamContent(new WaitingStream(this)) : new StringContent(text, Encoding.UTF8, "application/json") };
            if (RetryAfter is not null) response.Headers.TryAddWithoutValidation("Retry-After", RetryAfter); return response;
        }
    }
    private sealed class WaitingStream(Handler handler) : Stream
    {
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException(); public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        { handler.Entered.TrySetResult(); try { await Task.Delay(Timeout.Infinite, ct); } catch (OperationCanceledException) { handler.Cancelled.TrySetResult(); if (handler.Failure == "read-io") throw new IOException("private"); throw; } return 0; }
        public override void Flush() => throw new NotSupportedException(); public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException(); public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
