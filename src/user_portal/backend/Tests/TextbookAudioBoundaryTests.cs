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
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

public sealed partial class TextbookAudioBoundaryTests
{
    private const string Student = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
    private const string Other = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
    private const string Document = "22222222-2222-2222-2222-222222222222";
    private const string Node = "33333333-3333-3333-3333-333333333333";
    private const string Audio = "44444444-4444-4444-4444-444444444444";
    private const string Token = "private-capability_TOKEN0123";
    private const string Documents = "/api/textbook-audio/documents";
    private const string Structure = "/api/textbook-audio/documents/" + Document + "/structure";
    private const string NodeAudio = "/api/textbook-audio/nodes/" + Node + "/audio";
    private const string Playback = NodeAudio + "/" + Audio + "/playback";
    private const string Content = NodeAudio + "/" + Audio + "/content";
    private static readonly string[] JsonRoutes = [Documents, Structure, NodeAudio, Playback];

    private const string DocumentsBody = "{\"items\":[{\"id\":\"" + Document + "\",\"title\":\"Textbook.pdf\",\"subject\":\"English\",\"grade\":null,\"audioCount\":3,\"private\":\"x\"}],\"nextPageToken\":\"private\"}";
    private const string StructureBody = "{\"documentId\":\"" + Document + "\",\"parseId\":\"private\",\"nodes\":[{\"id\":\"" + Node + "\",\"levelName\":\"Unit\",\"name\":\"Unit 1\",\"path\":\"Unit 1\",\"audioCount\":1,\"startSequence\":1,\"children\":[]}]}";
    private const string NodeAudioBody = "{\"nodeId\":\"" + Node + "\",\"items\":[{\"id\":\"" + Audio + "\",\"fileName\":\"Unit1.mp3\",\"contentType\":\"audio/mpeg\",\"sizeBytes\":1024,\"playback\":\"private\"}]}";
    private const string PlaybackBody = "{\"audioId\":\"" + Audio + "\",\"url\":\"" + Content + "?token=" + Token + "\",\"expiresAt\":\"2026-10-23T10:05:00+00:00\",\"objectKey\":\"private\"}";

    private static string Query(string path) => path + "?studentId=" + Student;
    private static string BodyFor(string path) => path switch
    {
        Documents => DocumentsBody,
        Structure => StructureBody,
        NodeAudio => NodeAudioBody,
        _ => PlaybackBody
    };

    private static HttpClient Client(Factory f, bool authenticated = true)
    {
        f.AllowedStudents = [new StudentInfo { Id = Student.ToUpperInvariant(), Name = "Fixture student" }];
        var c = f.CreateClient();
        if (authenticated) c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: [new Claim("sub", "fixture-account")])));
        return c;
    }

    [Fact]
    public async Task AuthenticationAndFreshStudentLinkageApplyToEveryJsonReadAsync()
    {
        using var f = new Factory(); using var anonymous = Client(f, false); using var c = Client(f);
        foreach (var path in JsonRoutes)
        {
            using var noAuth = await anonymous.GetAsync(Query(path));
            Assert.Equal(HttpStatusCode.Unauthorized, noAuth.StatusCode); AssertPrivateHeaders(noAuth);
            using var forbidden = await c.GetAsync(path + "?studentId=" + Other);
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode); AssertPrivateHeaders(forbidden);
            Assert.Contains("STUDENT_FORBIDDEN", await forbidden.Content.ReadAsStringAsync());
        }
        Assert.Empty(f.Handler.Paths); Assert.Equal(4, f.FetcherCallCount);
        f.Handler.Body = PlaybackBody;
        using var good = await c.GetAsync(Query(Playback)); Assert.Equal(HttpStatusCode.OK, good.StatusCode);
        f.AllowedStudents = [];
        using var revoked = await c.GetAsync(Query(Playback)); Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
        Assert.Single(f.Handler.Paths); Assert.Equal(6, f.FetcherCallCount);
    }

    [Fact]
    public async Task ProjectionsAreWhitelistedAndForwardOnlyTheVerifiedStudentAsync()
    {
        using var f = new Factory(); using var c = Client(f);
        var expected = new Dictionary<string, string[]>
        {
            [Documents] = ["items"],
            [Structure] = ["documentId", "nodes"],
            [NodeAudio] = ["nodeId", "items"],
            [Playback] = ["audioId", "url", "expiresAt"]
        };
        foreach (var path in JsonRoutes)
        {
            f.Handler.Body = BodyFor(path);
            using var response = await c.GetAsync(Query(path) + "&ignored=secret");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode); AssertPrivateHeaders(response);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Equal(expected[path], JsonNode.Parse(body)!["data"]!.AsObject().Select(x => x.Key));
            Assert.DoesNotContain("private", body.Replace(Token, ""));
        }
        Assert.Equal(new[] { "id", "title", "subject", "grade", "audioCount" }, Item(DocumentsBody, Documents, f, c));
        Assert.Equal(new[] { "id", "levelName", "name", "path", "audioCount", "children" }, Item(StructureBody, Structure, f, c, "nodes"));
        Assert.Equal(new[] { "id", "fileName", "contentType", "sizeBytes" }, Item(NodeAudioBody, NodeAudio, f, c));
        Assert.All(f.Handler.Paths, path => Assert.EndsWith("?studentId=" + Student, path));
        Assert.Equal(JsonRoutes, f.Handler.Paths.Take(4).Select(path => path[..path.IndexOf('?')]));
        Assert.False(f.Handler.HasCredentials);
        Assert.DoesNotContain(f.Logs.Messages, x => x.Contains(Token));
    }

    private static IEnumerable<string> Item(string body, string path, Factory f, HttpClient c, string key = "items")
    {
        f.Handler.Body = body;
        var response = c.GetAsync(Query(path)).GetAwaiter().GetResult();
        var data = JsonNode.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult())!["data"]!;
        return data[key]![0]!.AsObject().Select(x => x.Key).ToArray();
    }

    [Fact]
    public async Task FiftyLevelStructureIsRebuiltAsync()
    {
        using var f = new Factory(); using var c = Client(f);
        var node = $"{{\"id\":\"{Guid.NewGuid():D}\",\"levelName\":\"L\",\"name\":\"N\",\"path\":\"P\",\"audioCount\":1,\"children\":[]}}";
        for (var level = 1; level < 50; level++)
            node = $"{{\"id\":\"{Guid.NewGuid():D}\",\"levelName\":\"L\",\"name\":\"N\",\"path\":\"P\",\"audioCount\":0,\"children\":[{node}]}}";
        f.Handler.Body = $"{{\"documentId\":\"{Document}\",\"nodes\":[{node}]}}";
        using var response = await c.GetAsync(Query(Structure));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("?studentId=not-a-guid")]
    [InlineData("?studentId=00000000-0000-0000-0000-000000000000")]
    [InlineData("?studentId=")]
    [InlineData("")]
    [InlineData("?studentId=" + Student + "&studentId=" + Student)]
    public async Task StudentIdMustBeOneNonemptyGuidBeforeAuthorizationAsync(string query)
    {
        using var f = new Factory(); using var c = Client(f);
        foreach (var path in JsonRoutes)
        {
            using var response = await c.GetAsync(path + query);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); AssertPrivateHeaders(response);
            Assert.Contains("TEXTBOOK_AUDIO_INVALID_REQUEST", await response.Content.ReadAsStringAsync());
        }
        Assert.Empty(f.Handler.Paths); Assert.Equal(0, f.FetcherCallCount);
    }

    [Theory]
    [InlineData("/api/textbook-audio/documents/not-a-guid/structure")]
    [InlineData("/api/textbook-audio/documents/00000000-0000-0000-0000-000000000000/structure")]
    [InlineData("/api/textbook-audio/documents/22222222222222222222222222222222/structure")]
    [InlineData("/api/textbook-audio/nodes/%20/audio")]
    [InlineData("/api/textbook-audio/nodes/" + Node + "/audio/not-a-guid/playback")]
    public async Task IdentifiersMustBeCanonicalGuidsAsync(string path)
    {
        using var f = new Factory(); using var c = Client(f);
        using var response = await c.GetAsync(Query(path));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(f.Handler.Paths); Assert.Equal(0, f.FetcherCallCount);
    }

    [Fact]
    public async Task UppercaseIdentifiersAreForwardedCanonicallyAsync()
    {
        using var f = new Factory(); using var c = Client(f); f.Handler.Body = NodeAudioBody;
        using var response = await c.GetAsync("/api/textbook-audio/nodes/" + Node.ToUpperInvariant() + "/audio?studentId=" + Student.ToUpperInvariant());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(NodeAudio + "?studentId=" + Student, f.Handler.Paths.Single());
    }

    [Fact]
    public async Task UnknownRouteAndUnsupportedMethodRemainUncacheableAsync()
    {
        using var f = new Factory(); using var c = Client(f);
        using var unknown = await c.GetAsync(Query(Playback + "/unknown"));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode); AssertPrivateHeaders(unknown);
        using var unsupported = await c.PostAsync(Query(Playback), null);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, unsupported.StatusCode); AssertPrivateHeaders(unsupported);
        Assert.Empty(f.Handler.Paths);
    }

    [Theory]
    [InlineData(400, 400, "INVALID_REQUEST")]
    [InlineData(404, 404, "NOT_FOUND")]
    [InlineData(422, 503, "UNAVAILABLE")]
    [InlineData(429, 503, "UNAVAILABLE")]
    [InlineData(500, 503, "UNAVAILABLE")]
    [InlineData(503, 503, "UNAVAILABLE")]
    [InlineData(201, 503, "UNAVAILABLE")]
    public async Task StudentStatusesMapSafelyAsync(int upstream, int expected, string code)
    {
        using var f = new Factory(); using var c = Client(f); f.Handler.Status = upstream; f.Handler.Body = "private provider";
        foreach (var path in JsonRoutes)
        {
            using var response = await c.GetAsync(Query(path)); Assert.Equal(expected, (int)response.StatusCode);
            var body = await response.Content.ReadAsStringAsync(); Assert.Contains("TEXTBOOK_AUDIO_" + code, body); Assert.DoesNotContain("private", body);
            AssertPrivateHeaders(response);
        }
    }

    [Theory]
    [InlineData(Documents, "{\"items\":[{\"id\":\"" + Document + "\",\"title\":\"T\",\"subject\":null,\"grade\":null,\"audioCount\":0}]}")]
    [InlineData(Documents, "{\"items\":[{\"id\":\"" + Document + "\",\"title\":\" \",\"subject\":null,\"grade\":null,\"audioCount\":1}]}")]
    [InlineData(Documents, "{\"items\":[{\"id\":\"" + Document + "\",\"title\":\"T\",\"subject\":3,\"grade\":null,\"audioCount\":1}]}")]
    [InlineData(Documents, "{\"items\":[{\"id\":\"not-a-guid\",\"title\":\"T\",\"subject\":null,\"grade\":null,\"audioCount\":1}]}")]
    [InlineData(Documents, "{\"items\":null}")]
    [InlineData(Structure, "{\"documentId\":\"99999999-9999-9999-9999-999999999999\",\"nodes\":[]}")]
    [InlineData(Structure, "{\"documentId\":\"" + Document + "\",\"nodes\":[{\"id\":\"" + Node + "\",\"levelName\":\"Unit\",\"name\":\"N\",\"path\":\"P\",\"audioCount\":-1,\"children\":[]}]}")]
    [InlineData(Structure, "{\"documentId\":\"" + Document + "\",\"nodes\":[{\"id\":\"" + Node + "\",\"levelName\":\"Unit\",\"name\":\"N\",\"path\":\"P\",\"audioCount\":1}]}")]
    [InlineData(NodeAudio, "{\"nodeId\":\"99999999-9999-9999-9999-999999999999\",\"items\":[]}")]
    [InlineData(NodeAudio, "{\"nodeId\":\"" + Node + "\",\"items\":[{\"id\":\"" + Audio + "\",\"fileName\":\"a\",\"contentType\":\"text/html\",\"sizeBytes\":1}]}")]
    [InlineData(NodeAudio, "{\"nodeId\":\"" + Node + "\",\"items\":[{\"id\":\"" + Audio + "\",\"fileName\":\"a\",\"contentType\":\"audio/mpeg\",\"sizeBytes\":0}]}")]
    [InlineData(Playback, "{\"audioId\":\"99999999-9999-9999-9999-999999999999\",\"url\":\"" + Content + "?token=" + Token + "\",\"expiresAt\":\"2026-10-23T10:05:00Z\"}")]
    [InlineData(Playback, "{\"audioId\":\"" + Audio + "\",\"url\":\"https://storage.example/private?token=" + Token + "\",\"expiresAt\":\"2026-10-23T10:05:00Z\"}")]
    [InlineData(Playback, "{\"audioId\":\"" + Audio + "\",\"url\":\"" + NodeAudio + "/99999999-9999-9999-9999-999999999999/content?token=" + Token + "\",\"expiresAt\":\"2026-10-23T10:05:00Z\"}")]
    [InlineData(Playback, "{\"audioId\":\"" + Audio + "\",\"url\":\"" + Content + "?token=" + Token + "&next=//evil\",\"expiresAt\":\"2026-10-23T10:05:00Z\"}")]
    [InlineData(Playback, "{\"audioId\":\"" + Audio + "\",\"url\":\"" + Content + "?token=" + Token + "\",\"expiresAt\":\"2026-10-23T10:05:00\"}")]
    [InlineData(Playback, "{\"audioId\":\"" + Audio + "\",\"url\":\"" + Content + "?token=" + Token + "\",\"expiresAt\":\"2026-10-23T10:05:00+01:00\"}")]
    [InlineData(Playback, "{\"audioId\":\"" + Audio + "\",\"url\":\"" + Content + "?token=" + Token + "\"}")]
    public async Task MalformedStudentDataNeverReturnsSuccessAsync(string path, string body)
    {
        using var f = new Factory(); using var c = Client(f); f.Handler.Body = body;
        using var response = await c.GetAsync(Query(path));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain(Token, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("network")]
    [InlineData("timeout")]
    [InlineData("malformed")]
    [InlineData("missing")]
    public async Task FailuresHaveStableSafe503Async(string failure)
    {
        using var f = new Factory(); using var c = Client(f); f.Handler.Failure = failure;
        foreach (var path in new[] { Query(Playback), Content + "?token=" + Token })
        {
            using var response = await c.GetAsync(path); Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.DoesNotContain("private", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task JsonDeadlineCoversTheResponseBodyAsync()
    {
        using var f = new Factory { Timeout = TimeSpan.FromMilliseconds(500) }; using var c = Client(f); f.Handler.Failure = "read";
        using var response = await c.GetAsync(Query(Playback)); Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        await f.Handler.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5)); AssertPrivateHeaders(response);
    }

    [Fact]
    public async Task CallerCancellationStopsStudentIoAsync()
    {
        using var f = new Factory(); using var c = Client(f); f.Handler.Failure = "send"; using var ct = new CancellationTokenSource();
        var task = c.GetAsync(Query(Playback), ct.Token); await f.Handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); ct.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        await f.Handler.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5)); Assert.Single(f.Handler.Paths);
    }

    [Fact]
    public async Task LinkageDependencyFailureDeniesWithoutCallingStudentAsync()
    {
        using var f = new Factory(); using var c = Client(f); f.StudentFetcherException = new HttpRequestException(Token);
        using var response = await c.GetAsync(Query(Playback)); Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(f.Handler.Paths); AssertPrivateHeaders(response); Assert.DoesNotContain(f.Logs.Messages, x => x.Contains(Token));
    }

    [Fact]
    public async Task AnonymousContentRelaysAudioBytesWithoutCredentialsOrLoggedTokensAsync()
    {
        using var f = new Factory(); using var anonymous = Client(f, false);
        f.Handler.Respond = _ => Bytes(HttpStatusCode.OK, [1, 2, 3, 4]);
        using var response = await anonymous.GetAsync(Content + "?token=" + Token + "&studentId=" + Student);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal("audio/mpeg", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(4, response.Content.Headers.ContentLength);
        Assert.Equal("bytes", response.Headers.AcceptRanges.Single());
        AssertPrivateHeaders(response);
        Assert.Equal(Content + "?token=" + Token, f.Handler.Paths.Single());
        Assert.Null(f.Handler.Ranges.Single());
        Assert.False(f.Handler.HasCredentials); Assert.Equal(0, f.FetcherCallCount);
        Assert.DoesNotContain(f.Logs.Messages, x => x.Contains(Token));
    }

    [Theory]
    [InlineData("bytes=2-", "bytes=2-")]
    [InlineData("bytes=-2", "bytes=-2")]
    [InlineData("bytes=0-1,2-3", null)]
    [InlineData("items=0-1", null)]
    public async Task OnlyASingleByteRangeIsForwardedAsync(string range, string? forwarded)
    {
        using var f = new Factory(); using var anonymous = Client(f, false);
        f.Handler.Respond = _ =>
        {
            var partial = Bytes(HttpStatusCode.PartialContent, [3, 4]);
            partial.Content.Headers.ContentRange = new ContentRangeHeaderValue(2, 3, 4);
            return partial;
        };
        using var request = new HttpRequestMessage(HttpMethod.Get, Content + "?token=" + Token);
        request.Headers.TryAddWithoutValidation("Range", range);
        using var response = await anonymous.SendAsync(request);
        Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);
        Assert.Equal("bytes 2-3/4", response.Content.Headers.ContentRange!.ToString());
        Assert.Equal(new byte[] { 3, 4 }, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(forwarded, f.Handler.Ranges.Single());
    }

    [Fact]
    public async Task UnsatisfiableRangeIsRelayedWithoutBodyAsync()
    {
        using var f = new Factory(); using var anonymous = Client(f, false);
        f.Handler.Respond = _ =>
        {
            var refused = new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable) { Content = new ByteArrayContent([]) };
            refused.Content.Headers.ContentRange = new ContentRangeHeaderValue(4);
            return refused;
        };
        using var response = await anonymous.GetAsync(Content + "?token=" + Token);
        Assert.Equal(HttpStatusCode.RequestedRangeNotSatisfiable, response.StatusCode);
        Assert.Equal("bytes */4", response.Content.Headers.ContentRange!.ToString());
    }

    [Theory]
    [InlineData(404, 404)]
    [InlineData(400, 503)]
    [InlineData(503, 503)]
    [InlineData(302, 503)]
    public async Task ContentFailuresBeforeBytesAreSafeJsonAsync(int upstream, int expected)
    {
        using var f = new Factory(); using var anonymous = Client(f, false); f.Handler.Status = upstream; f.Handler.Body = "\"private\"";
        using var response = await anonymous.GetAsync(Content + "?token=" + Token);
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.StartsWith("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.DoesNotContain("private", await response.Content.ReadAsStringAsync());
        AssertPrivateHeaders(response);
    }

    [Fact]
    public async Task NonAudioContentIsNeverRelayedAsync()
    {
        using var f = new Factory(); using var anonymous = Client(f, false);
        f.Handler.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<script>private</script>", Encoding.UTF8, "text/html") };
        using var response = await anonymous.GetAsync(Content + "?token=" + Token);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("private", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(Content, 400)]
    [InlineData(Content + "?token=a&token=b", 400)]
    [InlineData(Content + "?token=", 404)]
    [InlineData(Content + "?token=has%20space", 404)]
    [InlineData(Content + "?token=padded%3D", 404)]
    [InlineData("/api/textbook-audio/nodes/not-a-guid/audio/" + Audio + "/content?token=" + Token, 400)]
    public async Task InvalidContentRequestsNeverReachStudentAsync(string path, int expected)
    {
        using var f = new Factory(); using var anonymous = Client(f, false);
        using var response = await anonymous.GetAsync(path);
        Assert.Equal(expected, (int)response.StatusCode); AssertPrivateHeaders(response);
        Assert.Empty(f.Handler.Paths);
    }

    [Fact]
    public async Task FailureAfterBytesStartAbortsInsteadOfAppendingJsonAsync()
    {
        using var f = new Factory(); using var anonymous = Client(f, false);
        f.Handler.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new BreakingStream()) { Headers = { ContentType = new MediaTypeHeaderValue("audio/mpeg"), ContentLength = 1000 } }
        };
        await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            using var response = await anonymous.GetAsync(Content + "?token=" + Token, HttpCompletionOption.ResponseHeadersRead);
            await response.Content.ReadAsByteArrayAsync();
        });
    }

    private const string Listening = "/api/textbook-audio/listening/eeeeeeee-0000-4000-8000-000000000001";
    private static string ListeningBody(string extra = "", string completed = "false", string duration = "90000") =>
        "{\"visitId\":\"DDDDDDDD-0000-4000-8000-000000000001\",\"documentId\":\"" + Document + "\",\"scopeNodeId\":\"" + Node + "\",\"nodeId\":\"" + Node
        + "\",\"audioId\":\"" + Audio + "\",\"listenedMs\":3000,\"maxPositionMs\":3500,\"durationMs\":" + duration + ",\"completed\":" + completed + extra + "}";
    private static Task<HttpResponseMessage> PutListening(HttpClient client, string body, string query = "?studentId=" + Student) =>
        client.PutAsync(Listening + query, new StringContent(body, Encoding.UTF8, "application/json"));

    [Fact]
    public async Task ListeningReportsNeedLoginAndLinkageAndForwardOnlyCanonicalFieldsAsync()
    {
        using var f = new Factory(); using var anonymous = Client(f, false); using var c = Client(f);
        f.Handler.Respond = _ => new HttpResponseMessage(HttpStatusCode.NoContent);
        using (var noAuth = await PutListening(anonymous, ListeningBody())) { Assert.Equal(HttpStatusCode.Unauthorized, noAuth.StatusCode); AssertPrivateHeaders(noAuth); }
        using (var forbidden = await PutListening(c, ListeningBody(), "?studentId=" + Other)) Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Empty(f.Handler.Paths);
        using (var ok = await PutListening(c, ListeningBody())) { Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode); AssertPrivateHeaders(ok); }
        Assert.Equal(Listening + "?studentId=" + Student, f.Handler.Paths.Single());
        var (method, body) = f.Handler.Writes.Single();
        Assert.Equal("PUT", method);
        Assert.Equal("{\"visitId\":\"dddddddd-0000-4000-8000-000000000001\",\"documentId\":\"" + Document + "\",\"scopeNodeId\":\"" + Node + "\",\"nodeId\":\"" + Node
            + "\",\"audioId\":\"" + Audio + "\",\"listenedMs\":3000,\"maxPositionMs\":3500,\"durationMs\":90000,\"completed\":false}", body);
        Assert.False(f.Handler.HasCredentials);
    }

    [Theory]
    [InlineData(",\"extra\":1", "false", "90000")]
    [InlineData("", "\"yes\"", "90000")]
    [InlineData("", "false", "0")]
    [InlineData("", "false", "\"90000\"")]
    [InlineData("", "false", "86400001")]
    public async Task MalformedListeningReportsNeverReachAuthorizationOrStudentAsync(string extra, string completed, string duration)
    {
        using var f = new Factory(); using var c = Client(f);
        using var response = await PutListening(c, ListeningBody(extra, completed, duration));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); AssertPrivateHeaders(response);
        using var notJson = await PutListening(c, "not json"); Assert.Equal(HttpStatusCode.BadRequest, notJson.StatusCode);
        using var badSession = await c.PutAsync("/api/textbook-audio/listening/not-a-guid?studentId=" + Student, new StringContent(ListeningBody(), Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, badSession.StatusCode);
        using var tooLarge = await PutListening(c, ListeningBody(",\"pad\":\"" + new string('x', 5000) + "\""));
        Assert.Equal(HttpStatusCode.BadRequest, tooLarge.StatusCode);
        Assert.Empty(f.Handler.Paths); Assert.Equal(0, f.FetcherCallCount);
    }

    [Theory]
    [InlineData(400, 400, "AUDIO_INVALID_REQUEST")]
    [InlineData(404, 404, "AUDIO_NOT_FOUND")]
    [InlineData(409, 409, "LISTENING_CONFLICT")]
    [InlineData(500, 503, "AUDIO_UNAVAILABLE")]
    [InlineData(200, 503, "AUDIO_UNAVAILABLE")]
    public async Task StudentListeningStatusesMapSafelyAsync(int upstream, int expected, string code)
    {
        using var f = new Factory(); using var c = Client(f);
        f.Handler.Respond = _ => new HttpResponseMessage((HttpStatusCode)upstream) { Content = new StringContent("private provider") };
        using var response = await PutListening(c, ListeningBody());
        Assert.Equal(expected, (int)response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(); Assert.Contains("TEXTBOOK_" + code, body); Assert.DoesNotContain("private", body);
    }

    private static void AssertPrivateHeaders(HttpResponseMessage response)
    {
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
    }

    private static HttpResponseMessage Bytes(HttpStatusCode status, byte[] bytes) =>
        new(status) { Content = new ByteArrayContent(bytes) { Headers = { ContentType = new MediaTypeHeaderValue("audio/mpeg") } } };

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
                services.AddHttpClient(StudentTextbookAudioProxyService.JsonClient).ConfigureHttpClient(client => client.Timeout = Timeout).ConfigurePrimaryHttpMessageHandler(() => Handler);
                services.AddHttpClient(Ruoyu.Study.PortalAuthBff.Shared.Services.ListeningCalendarProxy.ClientName).ConfigurePrimaryHttpMessageHandler(() => Handler);
                services.AddHttpClient(StudentTextbookAudioProxyService.ContentClient).ConfigurePrimaryHttpMessageHandler(() => Handler);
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
        internal string Body = PlaybackBody; internal int Status = 200; internal string? Failure;
        internal Func<HttpRequestMessage, HttpResponseMessage>? Respond;
        internal bool HasCredentials; internal List<string> Paths { get; } = []; internal List<string?> Ranges { get; } = [];
        internal List<(string Method, string? Body)> Writes { get; } = [];
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            lock (Paths) { Paths.Add(request.RequestUri!.PathAndQuery); Ranges.Add(request.Headers.TryGetValues("Range", out var range) ? range.Single() : null); }
            if (request.Method != HttpMethod.Get) Writes.Add((request.Method.Method, request.Content is null ? null : await request.Content.ReadAsStringAsync(ct)));
            HasCredentials |= request.Headers.Any(h => h.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
                || h.Key.Equals("Cookie", StringComparison.OrdinalIgnoreCase) || h.Key.Contains("Secret", StringComparison.OrdinalIgnoreCase));
            if (Failure == "network") throw new HttpRequestException("private"); if (Failure == "timeout") throw new TaskCanceledException("private");
            if (Failure == "send") { Entered.TrySetResult(); try { await Task.Delay(System.Threading.Timeout.Infinite, ct); } catch (OperationCanceledException) { Cancelled.TrySetResult(); throw; } }
            if (Failure == "read") return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new WaitingStream(this)) };
            if (Respond is not null) return Respond(request);
            var text = Failure == "malformed" ? "private JSON" : Failure == "missing" ? "{}" : "{\"success\":true,\"data\":" + Body + "}";
            return new HttpResponseMessage((HttpStatusCode)Status) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class WaitingStream(Handler handler) : Stream
    {
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException(); public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        { handler.Entered.TrySetResult(); try { await Task.Delay(System.Threading.Timeout.Infinite, ct); } catch (OperationCanceledException) { handler.Cancelled.TrySetResult(); throw; } return 0; }
        public override void Flush() => throw new NotSupportedException(); public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException(); public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class BreakingStream : Stream
    {
        private int _reads;
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException(); public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            if (_reads++ > 0) throw new IOException("private");
            buffer.Span[..10].Fill(7);
            return ValueTask.FromResult(10);
        }
        public override void Flush() => throw new NotSupportedException(); public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException(); public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
