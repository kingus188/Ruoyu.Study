using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.Consul.Shared;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class AiTutorBoundaryTests
{
    private const string Recognize = "/api/ai-tutor/problems/recognize";
    private const string Solve = "/api/ai-tutor/problems/solve";
    private static HttpRequestMessage Request(string body, string path = Recognize, string? token = "valid", string media = "application/json")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(body, Encoding.UTF8, media) };
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AiTutorFactory.Token(token == "valid" ? null : token));
        return request;
    }

    [Theory]
    [InlineData(null)] [InlineData("expired")] [InlineData("signature")] [InlineData("issuer")] [InlineData("audience")]
    public async Task ProductionJwtRejectsBeforeReadingEveryAcceptedBodyAsync(string? invalid)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        foreach (var path in new[] { Recognize, Solve })
        foreach (var body in new[] { "{}", "{", new string('x', AiTutorJson.MaxBytes + 1) })
        {
            using var request = Request(body, path, invalid); using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); Assert.True(response.Headers.CacheControl!.NoStore);
        }
        Assert.Empty(f.Handler.Calls);
    }

    [Theory]
    [InlineData("{\"text\":\"  question  \",\"unknown\":\"private\",\"Text\":\"ignored\"}", "{\"text\":\"question\"}")]
    [InlineData("{\"text\":\" \",\"image\":\"data:image/png;base64,\"}", "{\"image\":\"data:image/png;base64,\"}")]
    [InlineData("{\"image\":\"data:image/jpeg;base64,not-base64!\"}", "{\"image\":\"data:image/jpeg;base64,not-base64!\"}")]
    [InlineData("{\"image\":\"data:image/webp;base64,a\"}", "{\"image\":\"data:image/webp;base64,a\"}")]
    [InlineData("{\"text\":\"\\uFEFFq\\uFEFF\"}", "{\"text\":\"q\"}")]
    [InlineData("{\"text\":\"\\u0085\"}", "{\"text\":\"\\u0085\"}")]
    [InlineData("{\"text\":\"\\ud800\"}", "{\"text\":\"\\ud800\"}")]
    public async Task RecognizeProjectsOnlyExactNormalizedFieldsAsync(string input, string expected)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        using var request = Request(input, Recognize + "?destination=https://wrong.invalid&query=private");
        request.Headers.Add("Cookie", "cookie-canary"); request.Headers.Add("X-Admin-AppSecret", "header-canary");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("{\"subject\":\"\",\"question\":\"recognized\"}", await response.Content.ReadAsStringAsync());
        var sent = Assert.Single(f.Handler.Calls);
        Assert.Equal("https://provider.example.test/prefix/api/v1/problems/recognize", sent.Uri.AbsoluteUri);
        Assert.Equal(expected, sent.Body); Assert.Equal(new[] { "Accept" }, sent.Headers.Keys); Assert.Equal("application/json", sent.Headers["Accept"]);
        Assert.Throws<ObjectDisposedException>(() => sent.Original.Content!.ReadAsStringAsync().GetAwaiter().GetResult());
        Assert.NotEmpty(f.Logs.Messages);
        Assert.DoesNotContain(f.Logs.Messages, x => x.Contains(request.Headers.Authorization!.Parameter!) || x.Contains("cookie-canary") || x.Contains("header-canary"));
    }

    [Fact]
    public async Task SolvePreservesEmptyUntrimmedSubjectOriginalImageAndWorkedSolutionAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        foreach (var subject in new[] { "", "  ", "unlisted-subject" })
        {
            using var request = Request(JsonSerializer.Serialize(new { subject, question = " \uFEFFquestion\t", image = "data:image/png;base64,original", userId = "ignored" }), Solve);
            using var response = await client.SendAsync(request); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("{\"answer\":\"x=2\",\"steps\":\"Subtract 1 from both sides: x=2.\",\"points\":\"Linear equations\"}", await response.Content.ReadAsStringAsync());
            using var sent = JsonDocument.Parse(f.Handler.Calls.Last().Body);
            Assert.Equal(subject, sent.RootElement.GetProperty("subject").GetString()); Assert.Equal("question", sent.RootElement.GetProperty("question").GetString());
            Assert.Equal("data:image/png;base64,original", sent.RootElement.GetProperty("image").GetString());
            Assert.Equal(3, sent.RootElement.EnumerateObject().Count()); Assert.EndsWith("/prefix/api/v1/problems/solve", f.Handler.Calls.Last().Uri.AbsoluteUri);
        }
    }

    [Theory]
    [InlineData("{}", false)] [InlineData("[]", false)] [InlineData("null", false)] [InlineData("{", false)]
    [InlineData("{\"Text\":\"q\"}", false)] [InlineData("{\"text\":null}", false)] [InlineData("{\"text\":1}", false)]
    [InlineData("{\"text\":\"  \"}", false)] [InlineData("{\"text\":\"q\",\"image\":\"data:image/png;base64,a\"}", false)]
    [InlineData("{\"text\":\"q\",\"image\":\"\"}", false)] [InlineData("{\"image\":\"https://image.invalid/x\"}", false)]
    [InlineData("{\"image\":\"DATA:image/png;base64,a\"}", false)] [InlineData("{\"image\":\"data:image/gif;base64,a\"}", false)]
    [InlineData("{\"image\":null}", false)] [InlineData("{}", true)] [InlineData("{\"subject\":null,\"question\":\"q\"}", true)]
    [InlineData("{\"subject\":1,\"question\":\"q\"}", true)] [InlineData("{\"subject\":\"\",\"question\":null}", true)]
    [InlineData("{\"subject\":\"\",\"question\":\" \"}", true)] [InlineData("{\"Subject\":\"s\",\"question\":\"q\"}", true)]
    public async Task InvalidInputDoesNotCallProviderAsync(string body, bool solve)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient(); using var request = Request(body, solve ? Solve : Recognize);
        using var response = await client.SendAsync(request); Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.True(response.Headers.CacheControl!.NoStore); Assert.Empty(f.Handler.Calls);
    }

    [Fact]
    public async Task ExactCodePointLimitsIncludeAstralCombiningAndLoneUnitsAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        foreach (var atom in new[] { "a", "😀", "\u0301" })
        foreach (var over in new[] { 0, 1 })
        {
            var text = string.Concat(Enumerable.Repeat(atom, 2000 + over));
            using var request = Request(JsonSerializer.Serialize(new { text })); using var response = await client.SendAsync(request);
            Assert.Equal(over == 0 ? 200 : 400, (int)response.StatusCode);
            using var solve = Request(JsonSerializer.Serialize(new { subject = string.Concat(Enumerable.Repeat(atom, 20 + over)), question = "q" }), Solve);
            using var solved = await client.SendAsync(solve); Assert.Equal(over == 0 ? 200 : 400, (int)solved.StatusCode);
            using var question = Request(JsonSerializer.Serialize(new { subject = "", question = string.Concat(Enumerable.Repeat(atom, 4000 + over)) }), Solve);
            using var questioned = await client.SendAsync(question); Assert.Equal(over == 0 ? 200 : 400, (int)questioned.StatusCode);
        }
        Assert.Equal(1, AiTutorJson.CodePoints("\ud800")); Assert.Equal(1, AiTutorJson.CodePoints("😀")); Assert.Equal(2, AiTutorJson.CodePoints("e\u0301"));
        foreach (var over in new[] { 0, 1 })
        {
            const string prefix = "data:image/png;base64,";
            using var request = Request(JsonSerializer.Serialize(new { image = prefix + new string('a', 6_000_000 - prefix.Length + over) }));
            using var response = await client.SendAsync(request); Assert.Equal(over == 0 ? 200 : 400, (int)response.StatusCode);
        }
    }

    [Theory]
    [InlineData("text/plain")] [InlineData("application/json; charset=utf-16")] [InlineData("application/json; charset=latin1")]
    public async Task UnsupportedMediaIsSafeAsync(string media)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient(); using var request = Request("{}");
        request.Content!.Headers.ContentType = MediaTypeHeaderValue.Parse(media);
        using var response = await client.SendAsync(request); Assert.Equal(415, (int)response.StatusCode); Assert.Empty(f.Handler.Calls);
    }

    [Fact]
    public async Task EncodedAndInvalidUtf8RequestsAreRejectedAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        using var encoded = Request("{\"text\":\"q\"}"); encoded.Content!.Headers.ContentEncoding.Add("gzip");
        using var e = await client.SendAsync(encoded); Assert.Equal(415, (int)e.StatusCode);
        using var invalid = Request("{}"); invalid.Content = new ByteArrayContent([0x7b, 0x22, 0xff, 0x22, 0x3a, 0x31, 0x7d]); invalid.Content.Headers.ContentType = new("application/json");
        using var i = await client.SendAsync(invalid); Assert.Equal(400, (int)i.StatusCode); Assert.Empty(f.Handler.Calls);
    }

    [Theory]
    [InlineData(false, 0)] [InlineData(false, 1)] [InlineData(true, 0)] [InlineData(true, 1)]
    public async Task ExactAndOversizeKnownAndUnknownInputBytesAreBoundedAsync(bool unknown, int over)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        const string prefix = "{\"text\":\"q\",\"ignored\":\""; const string suffix = "\"}";
        var body = prefix + new string('a', AiTutorJson.MaxBytes + over - prefix.Length - suffix.Length) + suffix;
        using var request = Request(body);
        using var stream = new CountingStream(Encoding.UTF8.GetBytes(body));
        if (unknown) { request.Content = new StreamContent(stream); request.Content.Headers.ContentType = new("application/json"); }
        using var response = await client.SendAsync(request); Assert.Equal(over == 0 ? 200 : 413, (int)response.StatusCode);
        Assert.Equal(over == 0 ? 1 : 0, f.Handler.Calls.Count); if (unknown) Assert.InRange(stream.ReadBytes, 0, AiTutorJson.MaxBytes + 1);
    }

    [Fact]
    public async Task SerializedEscapingIsAlsoBoundedBeforeSendAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        using var request = Request("{\"image\":\"data:image/png;base64," + new string('\u00e9', 1_500_000) + "\"}");
        using var response = await client.SendAsync(request); Assert.Equal(413, (int)response.StatusCode); Assert.Empty(f.Handler.Calls);
    }

    [Fact]
    public async Task UnknownNestedFieldsAndAbsentCharsetDoNotChangeTheProjectionAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        var nested = new string('[', 100) + "0" + new string(']', 100);
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{\"subject\":\"\",\"question\":\"q\",\"ignored\":" + nested + "}"));
        using var request = Request("{\"text\":\"q\",\"ignored\":" + nested + "}"); request.Content!.Headers.ContentType = new("application/json");
        using var response = await client.SendAsync(request); Assert.Equal(200, (int)response.StatusCode);
        Assert.Equal("{\"text\":\"q\"}", Assert.Single(f.Handler.Calls).Body); Assert.Equal("{\"subject\":\"\",\"question\":\"q\"}", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public async Task ChunkedPublicErrorsHaveTheSameCompleteBodyBoundAsync(int over)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        const string prefix = "{\"error\":{\"code\":\"INVALID_REQUEST\",\"message\":\"public\"},\"ignored\":\""; const string suffix = "\"}";
        using var stream = new CountingStream(Encoding.UTF8.GetBytes(prefix + new string('a', AiTutorJson.MaxBytes + over - prefix.Length - suffix.Length) + suffix));
        f.Handler.Respond = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StreamContent(stream) { Headers = { ContentType = new("application/json") } } });
        using var request = Request("{\"text\":\"q\"}"); using var response = await client.SendAsync(request);
        Assert.Equal(over == 0 ? 400 : 502, (int)response.StatusCode); Assert.True(stream.Disposed); Assert.Equal(AiTutorJson.MaxBytes + over, stream.ReadBytes);
    }

    [Theory]
    [InlineData(400, "INVALID_REQUEST", false)] [InlineData(400, "INVALID_REQUEST", true)]
    [InlineData(400, "REQUEST_CANCELLED", false)] [InlineData(400, "REQUEST_CANCELLED", true)]
    [InlineData(413, "PAYLOAD_TOO_LARGE", false)] [InlineData(413, "PAYLOAD_TOO_LARGE", true)] [InlineData(422, "PROBLEM_UNRECOGNIZED", false)]
    [InlineData(502, "LLM_UNAVAILABLE", false)] [InlineData(502, "LLM_UNAVAILABLE", true)] [InlineData(502, "SOLVE_FAILED", true)]
    public async Task OnlyDeclaredPublicErrorFieldsArePreservedAsync(int status, string code, bool solve)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response(JsonSerializer.Serialize(new { error = new { code, message = "<b>public text</b>", secret = "discard-me" }, secret = "discard-me" }), status));
        using var request = Request(solve ? "{\"subject\":\"\",\"question\":\"q\"}" : "{\"text\":\"q\"}", solve ? Solve : Recognize);
        using var response = await client.SendAsync(request); Assert.Equal(status, (int)response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "error" }, json.RootElement.EnumerateObject().Select(x => x.Name));
        Assert.Equal(new[] { "code", "message" }, json.RootElement.GetProperty("error").EnumerateObject().Select(x => x.Name));
        Assert.Equal("<b>public text</b>", json.RootElement.GetProperty("error").GetProperty("message").GetString());
    }

    [Theory]
    [InlineData(422, "{\"error\":{\"code\":\"SOLVE_FAILED\",\"message\":\"private\"}}", "application/json")]
    [InlineData(502, "{\"error\":{\"code\":\"PROBLEM_UNRECOGNIZED\",\"message\":\"private\"}}", "application/json")]
    [InlineData(500, "{\"error\":{\"code\":\"LLM_UNAVAILABLE\",\"message\":\"private\"}}", "application/json")]
    [InlineData(302, "{}", "application/json")] [InlineData(200, "<html>private</html>", "text/html")]
    [InlineData(200, "private", "application/json")] [InlineData(200, "{}", "application/json")]
    [InlineData(200, "{\"subject\":null,\"question\":\"q\"}", "application/json")]
    [InlineData(200, "{\"subject\":1,\"question\":\"q\"}", "application/json")]
    [InlineData(200, "{\"subject\":\"\",\"question\":null}", "application/json")]
    [InlineData(200, "{\"subject\":\"\",\"question\":\"\"}", "application/json")]
    [InlineData(400, "{\"error\":{\"code\":\"UNKNOWN\",\"message\":\"private\"}}", "application/json")]
    [InlineData(400, "{\"error\":{\"code\":\"INVALID_REQUEST\",\"message\":null}}", "application/json")]
    public async Task UnexpectedResponseIsFixedSafe502Async(int status, string body, string media)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => { var r = AiTutorFactory.Response(body, status, media); r.Headers.Add("X-Private", "private"); return Task.FromResult(r); };
        using var request = Request("{\"text\":\"q\"}"); using var response = await client.SendAsync(request);
        Assert.Equal(502, (int)response.StatusCode); Assert.DoesNotContain("private", await response.Content.ReadAsStringAsync()); Assert.False(response.Headers.Contains("X-Private")); Assert.True(response.Headers.CacheControl!.NoStore);
    }

    [Theory]
    [InlineData(false, 0)] [InlineData(false, 1)] [InlineData(true, 0)] [InlineData(true, 1)]
    public async Task CompleteResponseBoundAllowsLargeWorkedSolutionsAsync(bool chunked, int over)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        const string prefix = "{\"answer\":\"a\",\"steps\":\""; const string suffix = "\",\"points\":\"\"}";
        var bytes = Encoding.UTF8.GetBytes(prefix + new string('t', AiTutorJson.MaxBytes + over - prefix.Length - suffix.Length) + suffix);
        using var stream = new CountingStream(bytes); var content = chunked ? new StreamContent(stream) : (HttpContent)new ByteArrayContent(bytes);
        content.Headers.ContentType = new("application/json"); f.Handler.Respond = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        using var request = Request("{\"subject\":\"\",\"question\":\"q\"}", Solve); using var response = await client.SendAsync(request);
        Assert.Equal(over == 0 ? 200 : 502, (int)response.StatusCode);
        if (over == 0) Assert.Equal(AiTutorJson.MaxBytes, (await response.Content.ReadAsByteArrayAsync()).Length);
        Assert.True(stream.Disposed || !chunked); Assert.InRange(stream.ReadBytes, 0, AiTutorJson.MaxBytes + 1);
    }

    [Fact]
    public async Task ResponseProjectionPreservesUnicodeAndLoneSurrogatesWithoutExpandingTheBoundAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        const string prefix = "{\"answer\":\"a\",\"steps\":\""; const string suffix = "\",\"points\":\"\"}";
        foreach (var atom in new[] { "😀", "e\u0301", "\\n", "\\ud800" })
        {
            var available = AiTutorJson.MaxBytes - prefix.Length - suffix.Length;
            var size = Encoding.UTF8.GetByteCount(atom);
            var source = prefix + string.Concat(Enumerable.Repeat(atom, available / size)) + new string('a', available % size) + suffix;
            Assert.Equal(AiTutorJson.MaxBytes, Encoding.UTF8.GetByteCount(source));
            f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response(source));
            using var request = Request("{\"subject\":\"\",\"question\":\"q\"}", Solve); using var response = await client.SendAsync(request);
            Assert.Equal(200, (int)response.StatusCode); Assert.Equal(source, await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task SolvePreservesAllThreeStringsAndDropsTokenAndUnknownFieldsAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        var answer = " \uFEFFx=2😀e\u0301\t";
        var steps = "\n  First step.\n" + new string('s', 30_000) + "\n最后一步😀\n";
        foreach (var points in new[] { "", "  \uFEFF", "Linear equations\ne\u0301" })
        {
            f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response(JsonSerializer.Serialize(new { answer, steps, points, token = "discard-token", ignored = new { secret = "private" } })));
            using var request = Request("{\"subject\":\"\",\"question\":\"q\"}", Solve); using var response = await client.SendAsync(request);
            Assert.Equal(200, (int)response.StatusCode); Assert.True(response.Headers.CacheControl!.NoStore);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(new[] { "answer", "steps", "points" }, json.RootElement.EnumerateObject().Select(x => x.Name));
            Assert.Equal(answer, json.RootElement.GetProperty("answer").GetString()); Assert.Equal(steps, json.RootElement.GetProperty("steps").GetString());
            Assert.Equal(points, json.RootElement.GetProperty("points").GetString());
        }
        // U+0085 is usable under the provider's ECMAScript trim semantics.
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{\"answer\":\"\\u0085\",\"steps\":\"\\u0085\",\"points\":\"\"}"));
        using var usable = Request("{\"subject\":\"\",\"question\":\"q\"}", Solve); using var accepted = await client.SendAsync(usable);
        Assert.Equal(200, (int)accepted.StatusCode);
        using var acceptedJson = JsonDocument.Parse(await accepted.Content.ReadAsStringAsync());
        Assert.Equal("\u0085", acceptedJson.RootElement.GetProperty("answer").GetString()); Assert.Equal("\u0085", acceptedJson.RootElement.GetProperty("steps").GetString());
    }

    [Fact]
    public async Task EverySolveFieldIsRequiredAndTypedAndAnswerAndStepsMustBeUsableAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        var invalid = new List<string> { "{\"token\":\"private\"}", "{}", "[]", "null", "{", "private" };
        foreach (var field in new[] { "answer", "steps", "points" })
        {
            var fields = new Dictionary<string, object?> { ["answer"] = "answer", ["steps"] = "steps", ["points"] = "" };
            fields.Remove(field); invalid.Add(JsonSerializer.Serialize(fields));
            foreach (var value in new object?[] { null, 1, true, new[] { "private" }, new { secret = "private" } })
            { fields[field] = value; invalid.Add(JsonSerializer.Serialize(fields)); }
            if (field == "points") continue;
            foreach (var blank in new[] { "", " \t\r\n", "\uFEFF\u00A0\u2028\u3000" })
            { fields[field] = blank; invalid.Add(JsonSerializer.Serialize(fields)); }
        }
        foreach (var body in invalid)
        {
            f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response(body));
            using var request = Request("{\"subject\":\"\",\"question\":\"q\"}", Solve); using var response = await client.SendAsync(request);
            Assert.Equal(502, (int)response.StatusCode); Assert.True(response.Headers.CacheControl!.NoStore);
            Assert.Equal("{\"error\":{\"code\":\"AI_TUTOR_UPSTREAM_ERROR\",\"message\":\"AI Tutor returned an unavailable or invalid response.\"}}", await response.Content.ReadAsStringAsync());
        }
        Assert.Equal(invalid.Count, f.Handler.Calls.Count);
    }

    [Fact]
    public async Task UnsupportedEncodingBadUtf8AndWrongEndpointSolveErrorsStaySafeAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        foreach (var kind in new[] { "encoding", "utf8", "charset", "media", "wrong-endpoint" })
        {
            f.Handler.Respond = (_, _) =>
            {
                var r = AiTutorFactory.Response(kind == "wrong-endpoint" ? "{\"error\":{\"code\":\"PROBLEM_UNRECOGNIZED\",\"message\":\"private\"}}" : "{\"answer\":\"private\",\"steps\":\"private\",\"points\":\"\"}", kind == "wrong-endpoint" ? 422 : 200);
                if (kind == "encoding") r.Content.Headers.ContentEncoding.Add("gzip");
                if (kind == "charset") r.Content.Headers.ContentType!.CharSet = "utf-16";
                if (kind == "media") r.Content.Headers.ContentType = new("text/html");
                if (kind == "utf8") { r.Content = new ByteArrayContent([0xff]); r.Content.Headers.ContentType = new("application/json"); }
                return Task.FromResult(r);
            };
            using var request = Request("{\"subject\":\"\",\"question\":\"q\"}", Solve); using var response = await client.SendAsync(request);
            Assert.Equal(502, (int)response.StatusCode); Assert.DoesNotContain("private", await response.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("bad")] [InlineData("file:///private")] [InlineData("https://user:password@host/")]
    [InlineData("https://host/?q=private")] [InlineData("https://host/#private")]
    public async Task DisabledConfigurationPreservesOtherPortalBoundariesAsync(string? url)
    {
        using var f = new AiTutorFactory { Url = url }; using var client = f.CreateClient();
        using var request = Request("{\"text\":\"q\"}"); using var response = await client.SendAsync(request);
        Assert.Equal(503, (int)response.StatusCode); Assert.True(response.Headers.CacheControl!.NoStore); Assert.Empty(f.Handler.Calls);
        using var health = await client.GetAsync("/health"); Assert.Equal(200, (int)health.StatusCode);
        using var login = await client.PostAsync("/api/auth/password-login", new StringContent("{}", Encoding.UTF8, "application/json")); Assert.Equal(400, (int)login.StatusCode);
        using var student = await client.PostAsync("/api/student/set-default", new StringContent("{}", Encoding.UTF8, "application/json")); Assert.Equal(401, (int)student.StatusCode);
        using var record = await client.GetAsync("/api/upload-record/list"); Assert.Equal(401, (int)record.StatusCode);
    }

    [Fact]
    public async Task NoStoreCoversMethodMismatchAndAllowedCorsPreflightAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        using var method = await client.GetAsync(Recognize); Assert.Equal(405, (int)method.StatusCode); Assert.True(method.Headers.CacheControl!.NoStore);
        using var options = new HttpRequestMessage(HttpMethod.Options, Recognize); options.Headers.Add("Origin", "http://localhost:5173"); options.Headers.Add("Access-Control-Request-Method", "POST");
        using var preflight = await client.SendAsync(options); Assert.Equal(204, (int)preflight.StatusCode); Assert.True(preflight.Headers.CacheControl!.NoStore); Assert.Empty(f.Handler.Calls);
    }

    [Fact]
    public void ConfigurationPrecedenceAndProductionTransportDefaultsRemainExplicit()
    {
        var previous = Environment.GetEnvironmentVariable("AiTutorService__Url");
        try
        {
            Environment.SetEnvironmentVariable("AiTutorService__Url", null);
            var baseline = new ConfigurationBuilder().AddEnvironmentVariables();
            RuoyuConsulConfigurationExtensions.ApplySnapshotWithExpectedPrecedence(baseline, new Dictionary<string, string?> { ["AiTutorService:Url"] = "http://lan.test:3010/tutor" });
            Assert.Equal("http://lan.test:3010/tutor/", new AiTutorOptions(baseline.Build()["AiTutorService:Url"]).BaseAddress!.AbsoluteUri);
            Environment.SetEnvironmentVariable("AiTutorService__Url", "https://override.test/base");
            var overridden = new ConfigurationBuilder().AddEnvironmentVariables();
            RuoyuConsulConfigurationExtensions.ApplySnapshotWithExpectedPrecedence(overridden, new Dictionary<string, string?> { ["AiTutorService:Url"] = "http://consul.test/" });
            Assert.Equal("https://override.test/base/", new AiTutorOptions(overridden.Build()["AiTutorService:Url"]).BaseAddress!.AbsoluteUri);
            var command = new ConfigurationBuilder().AddEnvironmentVariables().AddCommandLine(["--AiTutorService:Url=https://command.test/"]);
            RuoyuConsulConfigurationExtensions.ApplySnapshotWithExpectedPrecedence(command, new Dictionary<string, string?> { ["AiTutorService:Url"] = "http://consul.test/" });
            Assert.Equal("https://command.test/", command.Build()["AiTutorService:Url"]);
        }
        finally { Environment.SetEnvironmentVariable("AiTutorService__Url", previous); }
        using var handler = AiTutorClient.CreateHandler(); Assert.False(handler.UseCookies); Assert.False(handler.AllowAutoRedirect); Assert.Null(handler.ActivityHeadersPropagator); Assert.Equal(TimeSpan.FromSeconds(5), handler.ConnectTimeout); Assert.Equal(DecompressionMethods.None, handler.AutomaticDecompression);
        Assert.Equal(TimeSpan.FromSeconds(110), new AiTutorOptions(null).OperationTimeout);
        using var f = new AiTutorFactory(); using var client = f.CreateClient(); using var outbound = f.Services.GetRequiredService<IHttpClientFactory>().CreateClient("AiTutor"); Assert.Equal(Timeout.InfiniteTimeSpan, outbound.Timeout);
    }

    [Fact]
    public async Task RealSocketsDoNotPersistCookiesFollowRedirectsOrLeakCallerHeadersAsync()
    {
        using var listener = new ActivityListener { ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            SampleUsingParentId = (ref ActivityCreationOptions<string> _) => ActivitySamplingResult.AllData };
        ActivitySource.AddActivityListener(listener);
        using var activity = new Activity("synthetic-caller").SetIdFormat(ActivityIdFormat.W3C).Start();
        activity.AddBaggage("synthetic", "baggage-canary");
        var builder = WebApplication.CreateBuilder(); builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
        await using var server = builder.Build(); var calls = 0; var redirected = 0; var cookies = new List<string>(); var controlSawBaggage = false;
        server.MapPost("/diagnostic", (HttpContext context) =>
        {
            controlSawBaggage = context.Request.Headers["baggage"].ToString().Contains("baggage-canary")
                || context.Request.Headers["Correlation-Context"].ToString().Contains("baggage-canary");
            return Results.Ok();
        });
        server.MapPost("/prefix/api/v1/problems/recognize", async context =>
        {
            calls++; cookies.Add(context.Request.Headers.Cookie.ToString()); Assert.Equal(0, context.Request.Headers.Authorization.Count); Assert.False(context.Request.Headers.ContainsKey("X-Admin-AppSecret"));
            Assert.False(context.Request.Headers.ContainsKey("baggage")); Assert.False(context.Request.Headers.ContainsKey("traceparent")); Assert.False(context.Request.Headers.ContainsKey("tracestate"));
            Assert.False(context.Request.Headers.ContainsKey("Correlation-Context"));
            context.Response.ContentType = "application/json";
            if (calls == 1) { context.Response.Headers.SetCookie = "provider-cookie=private; Path=/"; await context.Response.WriteAsync("{\"subject\":\"\",\"question\":\"q\"}"); }
            else { context.Response.StatusCode = 302; context.Response.Headers.Location = "/redirect"; await context.Response.WriteAsync("{}"); }
        });
        server.Map("/redirect", () => { redirected++; return "private"; }); await server.StartAsync();
        var address = server.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var control = new HttpClient(new SocketsHttpHandler());
        using var controlResponse = await control.PostAsync(address + "/diagnostic", null);
        Assert.True(controlSawBaggage); // The control proves active runtime propagation, not an inert header check.
        using var f = new AiTutorFactory { RealTransport = true, Url = address + "/prefix" }; using var client = f.CreateClient();
        foreach (var status in new[] { 200, 502 })
        {
            using var request = Request("{\"text\":\"q\"}"); request.Headers.Add("Cookie", "caller-cookie=private"); request.Headers.Add("X-Admin-AppSecret", "private");
            request.Headers.Add("baggage", "synthetic=baggage-canary"); request.Headers.Add("traceparent", activity.Id);
            using var response = await client.SendAsync(request); Assert.Equal(status, (int)response.StatusCode); Assert.False(response.Headers.Contains("Set-Cookie"));
        }
        Assert.Equal(2, calls); Assert.Equal(0, redirected); Assert.All(cookies, x => Assert.Empty(x)); await server.StopAsync();
    }

    private sealed class CountingStream(byte[] bytes) : Stream
    {
        internal int ReadBytes; internal bool Disposed;
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        { ct.ThrowIfCancellationRequested(); var count = Math.Min(buffer.Length, bytes.Length - ReadBytes); bytes.AsMemory(ReadBytes, count).CopyTo(buffer); ReadBytes += count; return ValueTask.FromResult(count); }
        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
        public override int Read(byte[] b, int o, int c) => throw new NotSupportedException(); public override void Flush() => throw new NotSupportedException();
        public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException(); public override void SetLength(long v) => throw new NotSupportedException(); public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }
}
