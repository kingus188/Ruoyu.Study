using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class AiTutorChatTests
{
    internal const string Path = "/api/ai-tutor/tutoring/chat";
    private const string Body = "{\"messages\":[{\"role\":\"user\",\"content\":\"input-canary\"}]}";
    internal static HttpRequestMessage Request(string body = Body, string? token = "valid")
    {
        var r = new HttpRequestMessage(HttpMethod.Post, Path) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        if (token is not null) r.Headers.Authorization = new("Bearer", AiTutorFactory.Token(token == "valid" ? null : token));
        return r;
    }
    private static DefaultHttpContext Context(CancellationToken ct = default)
    {
        var c = new DefaultHttpContext { RequestAborted = ct }; c.Request.ContentType = "application/json";
        c.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(Body)); c.Response.Body = new MemoryStream(); return c;
    }
    private static AiTutorChatClient Service(AiTutorFactory f) => f.Services.GetRequiredService<AiTutorChatClient>();
    private static HttpResponseMessage Response(Stream stream) => new(HttpStatusCode.OK)
        { Content = new StreamContent(stream) { Headers = { ContentType = new("text/plain") } } };
    private static void Status(IActionResult result, int status) => Assert.Equal(status, Assert.IsType<ContentResult>(result).StatusCode);

    [Theory]
    [InlineData(null)] [InlineData("expired")] [InlineData("signature")] [InlineData("issuer")] [InlineData("audience")]
    public async Task ProductionAuthRunsBeforeBodyAndUpstreamAsync(string? invalid)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        foreach (var body in new[] { "{", new string('x', AiTutorJson.MaxBytes + 1), Body })
        {
            using var request = Request(body, invalid); using var response = await client.SendAsync(request);
            Assert.Equal(401, (int)response.StatusCode); Assert.True(response.Headers.CacheControl!.NoStore); Assert.Contains("no-transform", response.Headers.CacheControl.ToString());
        }
        Assert.Empty(f.Handler.Calls);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task FirstTextAndImageOnlyQuestionsNeedOnlyMessagesAsync(bool imageOnly)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("详细解答😀", media: "text/plain"));
        var body = imageOnly ? "{\"messages\":[{\"role\":\"user\",\"content\":\"\",\"image\":\"data:image/png;base64,original\"}]}" : Body;
        using var r = Request(body); using var response = await client.SendAsync(r);
        Assert.Equal(200, (int)response.StatusCode); Assert.Equal("详细解答😀", await response.Content.ReadAsStringAsync());
        var call = Assert.Single(f.Handler.Calls);
        Assert.Equal("https://provider.example.test/prefix/api/v1/tutoring/chat", call.Uri.AbsoluteUri);
        Assert.Equal(body, call.Body); // No recognize/solve call or token preflight.
    }

    [Theory]
    [InlineData("null")] [InlineData("1")] [InlineData("\"legacy-token-canary\"")] [InlineData("{}")]
    public async Task ExactHistoryProjectionKeepsAllImagesAndDropsLegacyAndNestedUnknownFieldsAsync(string legacy)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("片段", media: "text/plain"));
        var body = "{\"token\":" + legacy + ",\"ignored\":{},\"messages\":[{\"role\":\"user\",\"content\":\"\",\"image\":\"data:image/png;base64,first\",\"secret\":\"drop\"},{\"role\":\"assistant\",\"content\":\"  completed answer  \",\"image\":\"data:image/webp;base64,assistant\"},{\"role\":\"user\",\"content\":\"normal follow-up\",\"image\":\"data:image/jpeg;base64,second\",\"metadata\":{\"secret\":true}},{\"role\":\"user\",\"content\":\"\\ud800\"}]}";
        using var r = Request(body); r.RequestUri = new Uri(Path + "?destination=wrong&secret=query-canary", UriKind.Relative);
        r.Headers.Add("Cookie", "cookie-canary"); r.Headers.Add("X-Admin-AppSecret", "secret-canary");
        using var response = await client.SendAsync(r); Assert.Equal(200, (int)response.StatusCode); Assert.Equal("片段", await response.Content.ReadAsStringAsync());
        Assert.Equal("text/plain; charset=utf-8", response.Content.Headers.ContentType!.ToString()); Assert.True(response.Headers.CacheControl!.NoStore); Assert.Contains("no-transform", response.Headers.CacheControl.ToString());
        var call = Assert.Single(f.Handler.Calls); Assert.Equal("https://provider.example.test/prefix/api/v1/tutoring/chat", call.Uri.AbsoluteUri);
        Assert.Equal(new[] { "Accept" }, call.Headers.Keys); Assert.Equal("text/plain", call.Headers["Accept"]);
        Assert.DoesNotContain("ignored", call.Body); Assert.DoesNotContain("secret", call.Body); Assert.DoesNotContain("token", call.Body); Assert.DoesNotContain("metadata", call.Body); Assert.Contains("\\ud800", call.Body);
        using var json = JsonDocument.Parse(call.Body); Assert.Single(json.RootElement.EnumerateObject()); var messages = json.RootElement.GetProperty("messages");
        Assert.Equal(4, messages.GetArrayLength()); Assert.Equal("", messages[0].GetProperty("content").GetString());
        Assert.Equal("  completed answer  ", messages[1].GetProperty("content").GetString()); Assert.Equal("normal follow-up", messages[2].GetProperty("content").GetString());
        Assert.Equal(new[] { "data:image/png;base64,first", "data:image/webp;base64,assistant", "data:image/jpeg;base64,second" }, messages.EnumerateArray().Take(3).Select(m => m.GetProperty("image").GetString()));
        Assert.Throws<ObjectDisposedException>(() => call.Original.Content!.ReadAsStringAsync().GetAwaiter().GetResult());
    }

    [Theory]
    [InlineData("application/x-ndjson")] [InlineData("text/plain")]
    public async Task ReasoningFlagIsForwardedAndEitherProviderStreamPassesThroughAsync(string media)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        const string events = "{\"type\":\"reasoning\",\"text\":\"先看😀\"}\n{\"type\":\"text\",\"text\":\"答案\"}\n";
        var upstream = media == "text/plain" ? "答案" : events; // An older provider ignores the flag.
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response(upstream, media: media));
        using var r = Request("{\"reasoning\":true,\"messages\":[{\"role\":\"user\",\"content\":\"input-canary\"}]}");
        using var response = await client.SendAsync(r);
        Assert.Equal(200, (int)response.StatusCode); Assert.Equal(upstream, await response.Content.ReadAsStringAsync());
        Assert.Equal(media + "; charset=utf-8", response.Content.Headers.ContentType!.ToString()); Assert.True(response.Headers.CacheControl!.NoStore); Assert.Contains("no-transform", response.Headers.CacheControl.ToString());
        var call = Assert.Single(f.Handler.Calls);
        Assert.Equal("{\"messages\":[{\"role\":\"user\",\"content\":\"input-canary\"}],\"reasoning\":true}", call.Body);
        Assert.Equal("application/x-ndjson,text/plain", call.Headers["Accept"]);
    }

    [Theory]
    [InlineData("false")] [InlineData(null)]
    public async Task WithoutReasoningOnlyPlainTextIsRequestedAndAcceptedAsync(string? flag)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{\"type\":\"text\",\"text\":\"fragment-canary\"}\n", media: "application/x-ndjson"));
        using var r = Request(flag is null ? Body : "{\"reasoning\":" + flag + ",\"messages\":[{\"role\":\"user\",\"content\":\"input-canary\"}]}");
        using var response = await client.SendAsync(r);
        Assert.Equal(502, (int)response.StatusCode); Assert.DoesNotContain("canary", await response.Content.ReadAsStringAsync());
        var call = Assert.Single(f.Handler.Calls); Assert.Equal(Body, call.Body); Assert.Equal("text/plain", call.Headers["Accept"]);
    }

    [Theory]
    [InlineData("\"true\"")] [InlineData("1")] [InlineData("null")] [InlineData("{}")]
    public async Task NonBooleanReasoningIsRejectedBeforeUpstreamAsync(string flag)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        using var r = Request("{\"reasoning\":" + flag + ",\"messages\":[{\"role\":\"user\",\"content\":\"input-canary\"}]}");
        using var response = await client.SendAsync(r);
        Assert.Equal(400, (int)response.StatusCode); Assert.Empty(f.Handler.Calls);
    }

    [Fact]
    public async Task ValidationMatchesExactNestedSchemaAndCodePointBoundsAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("", media: "text/plain"));
        foreach (var body in new[] { "{}", "[]", "null", "{", "{\"messages\":[]}", "{\"Messages\":[{}]}", "{\"token\":1,\"messages\":[{}]}", "{\"messages\":null}" })
        { using var r = Request(body); using var response = await client.SendAsync(r); Assert.Equal(400, (int)response.StatusCode); }
        foreach (var message in new object[] { new { role = "system", content = "" }, new { role = "User", content = "" }, new { role = "user", content = (string?)null }, new { role = "user", content = 1 }, new { role = "user" }, new { role = "user", content = "", image = "https://bad/x" }, new { role = "user", content = "", image = "DATA:image/png;base64,a" }, new { role = "user", content = "", image = (string?)null } })
        { using var r = Request(JsonSerializer.Serialize(new { messages = new[] { message } })); using var response = await client.SendAsync(r); Assert.Equal(400, (int)response.StatusCode); }
        Assert.Empty(f.Handler.Calls);
        foreach (var count in new[] { 0, 1, 80, 81 })
        {
            using var r = Request(JsonSerializer.Serialize(new { messages = Enumerable.Repeat(new { role = "assistant", content = "" }, count) }));
            using var response = await client.SendAsync(r); Assert.Equal(count is 1 or 80 ? 200 : 400, (int)response.StatusCode);
        }
        foreach (var atom in new[] { "a", "😀", "\u0301" })
        foreach (var boundary in new[] { (Role: "user", Count: 2000, Status: 200), (Role: "user", Count: 2001, Status: 400), (Role: "assistant", Count: 2001, Status: 200), (Role: "assistant", Count: 20_000, Status: 200), (Role: "assistant", Count: 20_001, Status: 400) })
        {
            using var r = Request(JsonSerializer.Serialize(new { messages = new[] { new { role = boundary.Role, content = string.Concat(Enumerable.Repeat(atom, boundary.Count)) } } }));
            using var response = await client.SendAsync(r); Assert.Equal(boundary.Status, (int)response.StatusCode);
        }
        foreach (var prefix in new[] { "data:image/png;base64,", "data:image/jpeg;base64,", "data:image/webp;base64," })
        foreach (var over in new[] { 0, 1 })
        {
            using var r = Request(JsonSerializer.Serialize(new { messages = new[] { new { role = "user", content = "", image = prefix + new string('a', AiTutorJson.ChatImageChars - prefix.Length + over) } } }));
            using var response = await client.SendAsync(r); Assert.Equal(over == 0 ? 200 : 400, (int)response.StatusCode);
        }
    }

    [Fact]
    public async Task MultiImageTurnSizeIsProjectedAndValidatedAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("answer", media: "text/plain"));
        const string messages = "[{\"role\":\"user\",\"content\":\"\",\"image\":\"data:image/png;base64,AAAA\"},{\"role\":\"user\",\"content\":\"Both\",\"image\":\"data:image/png;base64,BBBB\"}]";
        using var valid = Request("{\"messages\":" + messages + ",\"turnSize\":2}");
        using var response = await client.SendAsync(valid);
        Assert.Equal(200, (int)response.StatusCode);
        using var body = JsonDocument.Parse(Assert.Single(f.Handler.Calls).Body);
        Assert.Equal(2, body.RootElement.GetProperty("turnSize").GetInt32());
        Assert.Equal(2, body.RootElement.GetProperty("messages").GetArrayLength());
        foreach (var size in new[] { "0", "10", "3", "1.5", "null", "\"2\"" })
        {
            using var invalid = Request("{\"messages\":" + messages + ",\"turnSize\":" + size + "}");
            using var rejected = await client.SendAsync(invalid);
            Assert.Equal(400, (int)rejected.StatusCode);
        }
        using var mixed = Request("{\"messages\":[{\"role\":\"user\",\"content\":\"\"},{\"role\":\"assistant\",\"content\":\"forged\"}],\"turnSize\":2}");
        using var mixedResponse = await client.SendAsync(mixed);
        Assert.Equal(400, (int)mixedResponse.StatusCode);
        Assert.Single(f.Handler.Calls);
    }

    [Fact]
    public async Task ChatRejectsDeclaredBodyOver128MiBAsync()
    {
        using var factory = new AiTutorFactory();
        using var client = factory.CreateClient();
        using var request = Request("{}");
        request.Content!.Headers.ContentLength = AiTutorJson.ChatBytes + 1L;
        using var response = await client.SendAsync(request);
        Assert.Equal(413, (int)response.StatusCode);
        Assert.Empty(factory.Handler.Calls);
    }

    [Fact]
    public async Task ChatAcceptsInputsBeyondTheLegacyEightMiBBoundAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient(); f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("", media: "text/plain"));
        const string prefix = "{\"messages\":[{\"role\":\"user\",\"content\":\"\",\"image\":\"data:image/png;base64,";
        const string middle = "\"},{\"role\":\"user\",\"content\":\"\",\"image\":\"data:image/jpeg;base64,";
        const string suffix = "\"}]}";
        var overhead = prefix.Length + middle.Length + suffix.Length;
        foreach (var unknown in new[] { false, true })
        foreach (var over in new[] { 0, 1 })
        {
            var padding = AiTutorJson.MaxBytes + over - overhead;
            var body = prefix + new string('a', padding / 2) + middle + new string('b', padding - padding / 2) + suffix;
            using var r = Request(body);
            if (unknown) { r.Content = new StreamContent(new NonSeekableStream(Encoding.UTF8.GetBytes(body))); r.Content.Headers.ContentType = new("application/json"); }
            var before = f.Handler.Calls.Count;
            using var response = await client.SendAsync(r); Assert.Equal(200, (int)response.StatusCode);
            Assert.Equal(before + 1, f.Handler.Calls.Count);
            Assert.Equal(AiTutorJson.MaxBytes + over, Encoding.UTF8.GetByteCount(f.Handler.Calls.Last().Body));
        }
        foreach (var over in new[] { 0, 1 })
        {
            // Supported image fields fit input, but Unicode escaping reaches/exceeds the outbound bound.
            var body = prefix + new string('é', 1_000_000) + middle + new string('a', AiTutorJson.MaxBytes - overhead - 6_000_000 + over) + suffix;
            Assert.True(Encoding.UTF8.GetByteCount(body) < AiTutorJson.MaxBytes);
            var before = f.Handler.Calls.Count;
            using var expanded = Request(body); using var e = await client.SendAsync(expanded); Assert.Equal(200, (int)e.StatusCode);
            Assert.Equal(before + 1, f.Handler.Calls.Count);
            Assert.Equal(AiTutorJson.MaxBytes + over, Encoding.UTF8.GetByteCount(f.Handler.Calls.Last().Body));
        }
        foreach (var media in new[] { "text/plain", "application/json; charset=utf-16" })
        { using var r = Request(); r.Content!.Headers.ContentType = MediaTypeHeaderValue.Parse(media); using var response = await client.SendAsync(r); Assert.Equal(415, (int)response.StatusCode); }
        using var encoded = Request(); encoded.Content!.Headers.ContentEncoding.Add("gzip"); using var enc = await client.SendAsync(encoded); Assert.Equal(415, (int)enc.StatusCode);
        using var bad = Request(); bad.Content = new ByteArrayContent([0xff]); bad.Content.Headers.ContentType = new("application/json"); using var b = await client.SendAsync(bad); Assert.Equal(400, (int)b.StatusCode);
    }

    [Theory]
    [InlineData(400, "INVALID_REQUEST")] [InlineData(400, "REQUEST_CANCELLED")]
    [InlineData(413, "PAYLOAD_TOO_LARGE")] [InlineData(502, "LLM_UNAVAILABLE")]
    public async Task PublicErrorsProjectOnlyAllowedEnvelopeAsync(int status, string code)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response(JsonSerializer.Serialize(new { error = new { code, message = "<b>public-canary</b>", internalDetail = "private-canary" } }), status));
        using var r = Request(); using var response = await client.SendAsync(r); Assert.Equal(status, (int)response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); Assert.Single(json.RootElement.EnumerateObject());
        Assert.Equal(new[] { "code", "message" }, json.RootElement.GetProperty("error").EnumerateObject().Select(x => x.Name)); Assert.True(response.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task UnexpectedHeadersBodiesStatusAndNetworkErrorsStaySafeAndLogsExcludeCanariesAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        foreach (var kind in new[] { "charset", "encoding", "html", "json-success", "redirect", "wrong-code", "legacy-code", "malformed", "large", "io", "http", "connect" })
        {
            f.Handler.Respond = (_, _) =>
            {
                if (kind == "io") throw new IOException("exception-canary"); if (kind == "http") throw new HttpRequestException("exception-canary");
                if (kind == "connect") throw new HttpRequestException("exception-canary", new TimeoutException("nested-canary"));
                if (kind == "legacy-code") return Task.FromResult(AiTutorFactory.Response("{\"error\":{\"code\":\"PROBLEM_TOKEN_INVALID\",\"message\":\"private-canary\"}}", 400));
                var r = AiTutorFactory.Response(kind == "large" ? new string('x', AiTutorJson.MaxBytes + 1) : "malformed-canary", kind is "malformed" or "large" or "wrong-code" ? 400 : kind == "redirect" ? 302 : 200, kind == "html" ? "text/html" : kind is "json-success" or "malformed" or "large" or "wrong-code" ? "application/json" : "text/plain");
                if (kind == "charset") r.Content.Headers.ContentType!.CharSet = "utf-16"; if (kind == "encoding") r.Content.Headers.ContentEncoding.Add("gzip");
                r.Headers.Add("X-Private", "header-canary"); r.Headers.Add("Set-Cookie", "cookie-canary"); return Task.FromResult(r);
            };
            using var r = Request(); using var response = await client.SendAsync(r); Assert.Equal(kind == "connect" ? 504 : 502, (int)response.StatusCode);
            Assert.DoesNotContain("canary", await response.Content.ReadAsStringAsync()); Assert.False(response.Headers.Contains("X-Private")); Assert.False(response.Headers.Contains("Set-Cookie"));
        }
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("fragment-canary", media: "text/plain"));
        using var success = Request(); using var ok = await client.SendAsync(success); Assert.Equal("fragment-canary", await ok.Content.ReadAsStringAsync());
        Assert.NotEmpty(f.Logs.Messages); Assert.Contains(f.Logs.Messages, x => x.Contains("AI Tutor chat failed"));
        foreach (var secret in new[] { "input-canary", "token-canary", "fragment-canary", "exception-canary", "nested-canary", "malformed-canary", "cookie-canary", "header-canary", "ai-secret-canary", success.Headers.Authorization!.Parameter! }) Assert.DoesNotContain(f.Logs.Messages, x => x.Contains(secret));
    }

    [Theory]
    [InlineData("input")] [InlineData("headers")] [InlineData("first")]
    public async Task FirstOutputClockStartsBeforeInputAndDoesNotRestartAtHeadersAsync(string phase)
    {
        using var f = new AiTutorFactory { ChatFirst = TimeSpan.FromMilliseconds(500), ChatIdle = TimeSpan.FromSeconds(3) }; using var client = f.CreateClient(); using var stream = new GateStream();
        f.Handler.Respond = async (_, ct) => { if (phase == "headers") await Task.Delay(Timeout.Infinite, ct); else await Task.Delay(300, ct); return Response(stream); };
        var c = Context(); if (phase == "input") c.Request.Body = stream;
        var watch = Stopwatch.StartNew(); Status(await Service(f).ExecuteAsync(c).WaitAsync(TimeSpan.FromSeconds(3)), 504);
        Assert.InRange(watch.Elapsed.TotalMilliseconds, 350, 1300); Assert.Equal(phase == "input" ? 0 : 1, f.Handler.Calls.Count);
        if (phase != "headers") Assert.True(stream.Cancelled.Task.IsCompleted); if (phase == "first") Assert.Equal(1, stream.Disposals);
    }

    [Theory]
    [InlineData("idle")] [InlineData("write")] [InlineData("flush")]
    public async Task IdleClockAlsoBoundsDownstreamWritesAndFlushesAsync(string phase)
    {
        using var f = new AiTutorFactory { ChatFirst = TimeSpan.FromSeconds(2), ChatIdle = TimeSpan.FromMilliseconds(250), ChatTotal = TimeSpan.FromMilliseconds(800) }; using var client = f.CreateClient();
        using var stream = new GateStream { First = "片段" }; f.Handler.Respond = (_, _) => Task.FromResult(Response(stream));
        var c = Context(); var lifetime = new Lifetime(); c.Features.Set<IHttpRequestLifetimeFeature>(lifetime);
        if (phase is "write" or "flush") c.Response.Body = new BlockingWriter(phase == "flush");
        var watch = Stopwatch.StartNew(); Assert.IsType<EmptyResult>(await Service(f).ExecuteAsync(c).WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.Equal(1, lifetime.Aborts); Assert.Equal(1, stream.Disposals); Assert.InRange(watch.Elapsed.TotalMilliseconds, 150, 1300);
    }

    [Fact]
    public async Task SlowButProgressingStreamRunsPastTheTotalBudgetAndCompletesWithoutAbortAsync()
    {
        using var f = new AiTutorFactory { ChatFirst = TimeSpan.FromSeconds(2), ChatIdle = TimeSpan.FromSeconds(3), ChatTotal = TimeSpan.FromMilliseconds(400) }; using var client = f.CreateClient();
        using var stream = new GateStream { First = "片段", Progress = true, ProgressReads = 12 }; stream.Release.TrySetResult(); // After the slow gaps the stream reaches EOF.
        f.Handler.Respond = (_, _) => Task.FromResult(Response(stream));
        var c = Context(); var lifetime = new Lifetime(); c.Features.Set<IHttpRequestLifetimeFeature>(lifetime);
        var watch = Stopwatch.StartNew(); Assert.IsType<EmptyResult>(await Service(f).ExecuteAsync(c).WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.Equal(0, lifetime.Aborts); Assert.Equal(1, stream.Disposals); Assert.True(stream.Reads > 3);
        Assert.InRange(watch.Elapsed.TotalMilliseconds, 900, 2900); // Twelve 80 ms gaps far exceed the 400 ms budget.
        Assert.Equal("片段" + new string('x', 12), Encoding.UTF8.GetString(((MemoryStream)c.Response.Body).ToArray()));
    }

    [Fact]
    public async Task TotalBudgetResetsOnWritesAndStillBoundsEachStallAsync()
    {
        using var f = new AiTutorFactory { ChatFirst = TimeSpan.FromSeconds(2), ChatIdle = TimeSpan.FromSeconds(5), ChatTotal = TimeSpan.FromMilliseconds(300) }; using var client = f.CreateClient();
        using var stream = new GateStream { First = "片段", Progress = true, ProgressReads = 3 }; f.Handler.Respond = (_, _) => Task.FromResult(Response(stream));
        var c = Context(); var lifetime = new Lifetime(); c.Features.Set<IHttpRequestLifetimeFeature>(lifetime);
        var watch = Stopwatch.StartNew(); Assert.IsType<EmptyResult>(await Service(f).ExecuteAsync(c).WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.Equal(1, lifetime.Aborts); Assert.Equal(1, stream.Disposals); Assert.True(stream.Reads >= 4);
        // The stall after the last successful write is cut by the reset total budget, not the 5 s idle budget.
        Assert.InRange(watch.Elapsed.TotalMilliseconds, 450, 2900);
        Assert.Equal("片段" + new string('x', 3), Encoding.UTF8.GetString(((MemoryStream)c.Response.Body).ToArray()));
    }

    [Fact]
    public async Task CallerCancellationStillWinsWhileProgressResetsTheTotalBudgetAsync()
    {
        using var f = new AiTutorFactory { ChatFirst = TimeSpan.FromSeconds(2), ChatIdle = TimeSpan.FromSeconds(3), ChatTotal = TimeSpan.FromMilliseconds(300) };
        using var client = f.CreateClient(); using var cancel = new CancellationTokenSource();
        using var stream = new GateStream { First = "片段", Progress = true };
        f.Handler.Respond = (_, _) => Task.FromResult(Response(stream));
        var c = Context(cancel.Token); var task = Service(f).ExecuteAsync(c);
        for (var i = 0; i < 150 && stream.Reads < 5; i++) await Task.Delay(20); // At least four successful writes reset the total.
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await task.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.True(stream.Cancelled.Task.IsCompleted); Assert.Equal(1, stream.Disposals);
        Assert.DoesNotContain(f.Logs.Messages, x => x.Contains("AI Tutor chat failed"));
    }

    [Theory]
    [InlineData("before")] [InlineData("input")] [InlineData("headers")] [InlineData("first")] [InlineData("after")] [InlineData("wrapped-input")] [InlineData("wrapped-first")] [InlineData("wrapped-headers")]
    public async Task CallerCancellationSettlesEveryPhaseAndWrappedFailureWithoutReplacementOrFailureLogAsync(string phase)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient(); using var cancel = new CancellationTokenSource(); using var stream = new GateStream { First = phase == "after" ? "fragment-canary" : null, Wrap = phase.StartsWith("wrapped") };
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Handler.Respond = async (_, ct) =>
        {
            if (phase.Contains("headers")) { entered.TrySetResult(); try { await Task.Delay(Timeout.Infinite, ct); } catch (OperationCanceledException) when (phase.StartsWith("wrapped")) { throw new HttpRequestException("exception-canary"); } }
            return Response(stream);
        };
        var c = Context(cancel.Token); if (phase.Contains("input")) c.Request.Body = stream; if (phase == "before") cancel.Cancel();
        var task = Service(f).ExecuteAsync(c);
        if (phase != "before") { await (phase.Contains("headers") ? entered.Task : stream.Entered.Task).WaitAsync(TimeSpan.FromSeconds(3)); cancel.Cancel(); }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await task.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.DoesNotContain(f.Logs.Messages, x => x.Contains("AI Tutor chat failed") || x.Contains("exception-canary"));
        if (!phase.Contains("input") && phase is not "before" && !phase.Contains("headers")) Assert.Equal(1, stream.Disposals);
    }

    [Fact]
    public async Task CancellationErrorAndCompletionRacesStayOwnedByTheirRequestAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient(); using var cancel = new CancellationTokenSource();
        using var stream = new GateStream { Wrap = true }; f.Handler.Respond = (_, _) => Task.FromResult(f.Handler.Calls.Count == 1 ? Response(stream) : AiTutorFactory.Response("second", media: "text/plain"));
        var first = Service(f).ExecuteAsync(Context(cancel.Token)); await stream.Entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        var c = Context(); var second = Service(f).ExecuteAsync(c); cancel.Cancel(); stream.Release.TrySetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await first.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.IsType<EmptyResult>(await second); Assert.Equal("second", Encoding.UTF8.GetString(((MemoryStream)c.Response.Body).ToArray())); Assert.Equal(2, f.Handler.Calls.Count); Assert.Equal(1, stream.Disposals);
    }

    [Theory]
    [InlineData(false, false)] [InlineData(false, true)] [InlineData(true, false)] [InlineData(true, true)]
    public async Task NetworkFailureBeforeOutputIsJsonAndAfterOutputAbortsWithoutAppendingAsync(bool partial, bool http)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        using var stream = new GateStream { First = partial ? "partial-canary" : null, Failure = http ? new HttpRequestException("exception-canary") : new IOException("exception-canary") };
        f.Handler.Respond = (_, _) => Task.FromResult(Response(stream));
        var c = Context(); var lifetime = new Lifetime(); c.Features.Set<IHttpRequestLifetimeFeature>(lifetime);
        var result = await Service(f).ExecuteAsync(c);
        if (partial) { Assert.IsType<EmptyResult>(result); Assert.Equal(1, lifetime.Aborts); Assert.Equal("partial-canary", Encoding.UTF8.GetString(((MemoryStream)c.Response.Body).ToArray())); }
        else { Status(result, 502); Assert.Equal(0, lifetime.Aborts); }
        Assert.Equal(1, stream.Disposals); Assert.Single(f.Handler.Calls); Assert.DoesNotContain(f.Logs.Messages, x => x.Contains("exception-canary") || x.Contains("partial-canary"));
    }

    [Fact]
    public async Task TotalDeadlineAlsoOwnsInputAndCallerWinsATimeoutRaceAsync()
    {
        using var f = new AiTutorFactory { ChatFirst = TimeSpan.FromSeconds(5), ChatTotal = TimeSpan.FromMilliseconds(250) }; using var client = f.CreateClient();
        using var stream = new GateStream(); var c = Context(); c.Request.Body = stream;
        Status(await Service(f).ExecuteAsync(c).WaitAsync(TimeSpan.FromSeconds(3)), 504); Assert.True(stream.Cancelled.Task.IsCompleted); Assert.Empty(f.Handler.Calls);
        using var cancel = new CancellationTokenSource();
        f.Handler.Respond = (_, _) => { cancel.Cancel(); throw new HttpRequestException("exception-canary", new TimeoutException()); };
        var before = f.Logs.Messages.Count(x => x.Contains("AI Tutor chat failed"));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service(f).ExecuteAsync(Context(cancel.Token)));
        Assert.Equal(before, f.Logs.Messages.Count(x => x.Contains("AI Tutor chat failed")));
    }

    [Fact]
    public async Task CancellationAtMalformedInputEofDoesNotReturnAReplacementErrorAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient(); using var cancel = new CancellationTokenSource();
        var c = Context(cancel.Token); c.Request.Body = new CancelAtEofStream(cancel);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service(f).ExecuteAsync(c));
        Assert.Empty(f.Handler.Calls); Assert.DoesNotContain(f.Logs.Messages, x => x.Contains("AI Tutor chat failed"));
    }

    [Fact]
    public async Task DisabledChatAndNoStoreCoverOtherRoutesMethodsAndCorsAsync()
    {
        using var f = new AiTutorFactory { Url = null }; using var client = f.CreateClient(); using var r = Request(); using var response = await client.SendAsync(r); Assert.Equal(503, (int)response.StatusCode);
        using var health = await client.GetAsync("/health"); Assert.Equal(200, (int)health.StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        using var method = await client.GetAsync(Path); Assert.Equal(405, (int)method.StatusCode); Assert.True(method.Headers.CacheControl!.NoStore);
        using var options = new HttpRequestMessage(HttpMethod.Options, Path); options.Headers.Add("Origin", "http://localhost:5173"); options.Headers.Add("Access-Control-Request-Method", "POST");
        using var cors = await client.SendAsync(options); Assert.Equal(204, (int)cors.StatusCode); Assert.True(cors.Headers.CacheControl!.NoStore); Assert.Empty(f.Handler.Calls);
        var defaults = new AiTutorOptions(null, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build().GetSection("AiTutorService"));
        Assert.Equal(TimeSpan.FromSeconds(110), defaults.OperationTimeout); Assert.Equal(TimeSpan.FromSeconds(110), defaults.ChatFirstOutputTimeout); Assert.Equal(TimeSpan.FromSeconds(30), defaults.ChatInactivityTimeout); Assert.Equal(TimeSpan.FromSeconds(165), defaults.ChatTotalTimeout);
    }

    [Fact]
    public void BudgetKeysAreOptionalIntegerSecondsAndInvalidValuesKeepDefaults()
    {
        Assert.Equal(TimeSpan.FromSeconds(110), new AiTutorOptions(null).OperationTimeout);
        foreach (var invalid in new[] { "abc", "", " ", "0", "-5", "+165", "1.5", "99999999999999" })
        {
            var section = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AiTutorService:OperationTimeoutSeconds"] = invalid,
                ["AiTutorService:ChatFirstOutputTimeoutSeconds"] = invalid,
                ["AiTutorService:ChatInactivityTimeoutSeconds"] = invalid,
                ["AiTutorService:ChatTotalTimeoutSeconds"] = invalid,
            }).Build().GetSection("AiTutorService");
            var fallback = new AiTutorOptions(null, section);
            Assert.Equal(TimeSpan.FromSeconds(110), fallback.OperationTimeout); Assert.Equal(TimeSpan.FromSeconds(110), fallback.ChatFirstOutputTimeout);
            Assert.Equal(TimeSpan.FromSeconds(30), fallback.ChatInactivityTimeout); Assert.Equal(TimeSpan.FromSeconds(165), fallback.ChatTotalTimeout);
        }
        var tuned = new AiTutorOptions(null, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AiTutorService:OperationTimeoutSeconds"] = "240",
            ["AiTutorService:ChatFirstOutputTimeoutSeconds"] = "200",
            ["AiTutorService:ChatInactivityTimeoutSeconds"] = "45",
            ["AiTutorService:ChatTotalTimeoutSeconds"] = "300",
        }).Build().GetSection("AiTutorService"));
        Assert.Equal(TimeSpan.FromSeconds(240), tuned.OperationTimeout); Assert.Equal(TimeSpan.FromSeconds(200), tuned.ChatFirstOutputTimeout);
        Assert.Equal(TimeSpan.FromSeconds(45), tuned.ChatInactivityTimeout); Assert.Equal(TimeSpan.FromSeconds(300), tuned.ChatTotalTimeout);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task RealLoopbackFirstFragmentAndSplitUtf8ReachClientBeforeContinuationAsync(bool empty)
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var builder = WebApplication.CreateBuilder(); builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
        await using var server = builder.Build();
        server.MapPost("/prefix/api/v1/tutoring/chat", async c =>
        {
            c.Response.ContentType = "text/plain";
            if (empty) return;
            var bytes = Encoding.UTF8.GetBytes("首😀片段");
            for (var i = 0; i < bytes.Length; i++) { await c.Response.Body.WriteAsync(bytes.AsMemory(i, 1)); await c.Response.Body.FlushAsync(); }
            first.TrySetResult(); await release.Task.WaitAsync(c.RequestAborted); await c.Response.WriteAsync("后续");
        });
        await server.StartAsync();
        try
        {
            var address = server.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var f = new AiTutorFactory { RealTransport = true, Url = address + "/prefix" }; using var client = f.CreateClient();
            using var r = Request(); using var response = await client.SendAsync(r, HttpCompletionOption.ResponseHeadersRead).WaitAsync(TimeSpan.FromSeconds(3));
            using var stream = await response.Content.ReadAsStreamAsync(); var bytes = new byte[Encoding.UTF8.GetByteCount("首😀片段")];
            if (!empty) { await first.Task.WaitAsync(TimeSpan.FromSeconds(3)); await stream.ReadExactlyAsync(bytes).AsTask().WaitAsync(TimeSpan.FromSeconds(3)); Assert.Equal("首😀片段", Encoding.UTF8.GetString(bytes)); Assert.False(release.Task.IsCompleted); }
            release.TrySetResult(); using var reader = new StreamReader(stream, Encoding.UTF8); Assert.Equal(empty ? "" : "后续", await reader.ReadToEndAsync());
        }
        finally { release.TrySetResult(); await server.StopAsync(); }
    }

    [Theory]
    [InlineData("body-cancel")] [InlineData("socket")]
    public async Task RealDownstreamCancellationAndSocketCloseCancelUpstreamPendingReadAsync(string phase)
    {
        using var f = new AiTutorFactory(); f.UseKestrel(0); using var client = f.CreateClient(); using var stream = new GateStream { First = "first" };
        f.Handler.Respond = (_, _) => Task.FromResult(Response(stream));
        if (phase == "body-cancel")
        {
            using var r = Request(); using var response = await client.SendAsync(r, HttpCompletionOption.ResponseHeadersRead); using var body = await response.Content.ReadAsStreamAsync();
            var bytes = new byte[5]; await body.ReadExactlyAsync(bytes); using var cancel = new CancellationTokenSource();
            var read = body.ReadAsync(new byte[10], cancel.Token).AsTask(); await stream.Entered.Task.WaitAsync(TimeSpan.FromSeconds(3)); cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await read); response.Dispose();
        }
        else
        {
            using var socket = new TcpClient(); await socket.ConnectAsync(client.BaseAddress!.Host, client.BaseAddress.Port); using var network = socket.GetStream();
            var data = Encoding.UTF8.GetBytes($"POST {Path} HTTP/1.1\r\nHost: localhost\r\nAuthorization: Bearer {AiTutorFactory.Token()}\r\nContent-Type: application/json\r\nContent-Length: {Encoding.UTF8.GetByteCount(Body)}\r\n\r\n{Body}");
            await network.WriteAsync(data); var bytes = new byte[4096]; Assert.True(await network.ReadAsync(bytes) > 0); await stream.Entered.Task.WaitAsync(TimeSpan.FromSeconds(3)); socket.Client.LingerState = new LingerOption(true, 0); socket.Close();
        }
        await stream.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        for (var i = 0; i < 100 && stream.Disposals == 0; i++) await Task.Delay(10);
        Assert.Equal(1, stream.Disposals); Assert.Single(f.Handler.Calls); Assert.DoesNotContain(f.Logs.Messages, x => x.Contains("AI Tutor chat failed"));
    }

    private sealed class GateStream : Stream
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal string? First; internal Exception? Failure; internal bool Progress; internal int ProgressReads = int.MaxValue; internal bool Wrap; internal int Reads; internal int Disposals;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            if (Reads++ == 0 && First is not null) return Encoding.UTF8.GetBytes(First, buffer.Span);
            Entered.TrySetResult();
            if (Failure is not null) throw Failure;
            try { if (Progress && ProgressReads-- > 0) { await Task.Delay(80, ct); buffer.Span[0] = (byte)'x'; return 1; } await Release.Task.WaitAsync(ct); ct.ThrowIfCancellationRequested(); return 0; }
            catch (OperationCanceledException) { Cancelled.TrySetResult(); if (Wrap) throw new IOException("exception-canary"); throw; }
        }
        // StreamContent/HttpContent may both dispose the same stream; count its idempotent release.
        protected override void Dispose(bool disposing) { if (disposing && Disposals == 0) Disposals++; base.Dispose(disposing); }
        public override bool CanRead => true; public override bool CanWrite => false; public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] b, int o, int c) => throw new NotSupportedException(); public override void Write(byte[] b, int o, int c) => throw new NotSupportedException(); public override void Flush() => throw new NotSupportedException(); public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException(); public override void SetLength(long l) => throw new NotSupportedException();
    }
    private sealed class CancelAtEofStream(CancellationTokenSource cancel) : MemoryStream(Encoding.UTF8.GetBytes("{"))
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> b, CancellationToken ct = default)
        { var read = await base.ReadAsync(b, ct); if (read == 0) cancel.Cancel(); return read; }
    }
    private sealed class NonSeekableStream(byte[] bytes) : MemoryStream(bytes)
    { public override bool CanSeek => false; }
    private sealed class Lifetime : IHttpRequestLifetimeFeature
    { public CancellationToken RequestAborted { get; set; } internal int Aborts; public void Abort() => Aborts++; }
    private sealed class BlockingWriter(bool blockFlush) : MemoryStream
    {
        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> b, CancellationToken ct = default) { if (!blockFlush) await Task.Delay(Timeout.Infinite, ct); await base.WriteAsync(b, ct); }
        public override async Task FlushAsync(CancellationToken ct) { if (blockFlush) await Task.Delay(Timeout.Infinite, ct); }
    }
}
