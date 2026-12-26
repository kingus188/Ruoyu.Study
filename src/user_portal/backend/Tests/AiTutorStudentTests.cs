using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class AiTutorStudentTests
{
    private const string Memory = "44444444-4444-4444-4444-444444444444";
    private const string Student = "11111111-1111-1111-1111-111111111111";
    private const string Conversation = "22222222-2222-2222-2222-222222222222";
    private const string Execution = "33333333-3333-3333-3333-333333333333";
    private static AiTutorFactory Factory()
    {
        var factory = new AiTutorFactory();
        factory.Archive.Respond = (request, _) =>
        {
            if (request.Method == HttpMethod.Put) return Task.FromResult(AiTutorFactory.Response("", 204));
            var id = request.Headers.TryGetValues("X-Client-Execution-Id", out var ids) ? ids.Single() : Execution;
            return Task.FromResult(AiTutorFactory.Response(JsonSerializer.Serialize(new
            {
                id, conversationId = Conversation, messages = new[] { new { role = "user", content = "question" } }
            })));
        };
        factory.Students.Add(new StudentInfo { Id = Student, Name = "Trusted student", Grade = 7 });
        return factory;
    }
    private static HttpRequestMessage Request(string path, HttpMethod? method = null, string? body = null)
    {
        var request = new HttpRequestMessage(method ?? HttpMethod.Get, "/api/ai-tutor/tutoring/" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AiTutorFactory.Token());
        request.Headers.Add("X-Agent-Owner", "forged-owner");
        request.Headers.Add("Cookie", "private-cookie");
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return request;
    }
    private static HttpResponseMessage Sse()
    {
        var response = AiTutorFactory.Response("event: text\ndata: {\"text\":\"answer\"}\n\nevent: done\ndata: {\"conversationId\":\"" + Conversation + "\",\"executionId\":\"" + Execution + "\"}\n\n", media: "text/event-stream");
        response.Headers.Add("X-Conversation-Id", Conversation); response.Headers.Add("X-Execution-Id", Execution);
        response.Headers.Add("X-Secret", "upstream-secret");
        return response;
    }

    [Fact]
    public async Task DefaultFlowAdmitsBeforeCallingExistingTutorAndCommitsBeforeDone()
    {
        using var f = Factory();
        f.OriginalsConfiguration["StudentService:Url"] = "https://students.example.test/prefix/";
        using var client = f.CreateClient();
        var inputId = Guid.NewGuid().ToString();
        f.Archive.Respond = (req, _) =>
        {
            if (req.Method == HttpMethod.Put)
            {
                Assert.EndsWith($"/executions/{inputId}/progress", req.RequestUri!.AbsolutePath);
                return Task.FromResult(AiTutorFactory.Response("", 204));
            }
            Assert.Empty(f.Handler.Calls);
            return Task.FromResult(AiTutorFactory.Response(JsonSerializer.Serialize(new {
                id = inputId, conversationId = Conversation, messages = new object[] {
                    new { role = "user", content = "old question" },
                    new { role = "assistant", content = "old answer" },
                    new { role = "user", content = "", image = "data:image/png;base64,AQID" },
                    new { role = "user", content = "question", image = "data:image/png;base64,BQYH" }
                }
            })));
        };
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response(
            "event: reasoning\ndata: {\"text\":\"private\"}\n\nevent: text\ndata: {\"text\":\"answer\"}\n\nevent: done\ndata: {}\n\n",
            media: "text/event-stream"));
        using var chat = Request("chat?studentId=" + Student, HttpMethod.Post,
            $$"""{"conversationId":"{{Conversation}}","messages":[{"role":"user","content":"question"}]}""");
        chat.Headers.Add("X-Client-Execution-Id", inputId);
        chat.Headers.Add("X-Ruoyu-Account-Id", "forged");
        using var answer = await client.SendAsync(chat);
        var events = await answer.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Contains("event: done", events); Assert.Contains("event: reasoning", events);
        Assert.Contains(inputId, events); Assert.Contains(Conversation, events);
        var agent = Assert.Single(f.Handler.Calls);
        Assert.Contains("old answer", agent.Body); Assert.Contains("AQID", agent.Body);
        Assert.Contains("\"turnSize\":2", agent.Body);
        Assert.False(agent.Headers.ContainsKey("X-Agent-Owner"));
        Assert.False(agent.Headers.ContainsKey("X-Ruoyu-Account-Id"));
        Assert.False(agent.Headers.ContainsKey("X-Client-Execution-Id"));
        Assert.DoesNotContain("conversationId", agent.Body);
        Assert.All(f.Archive.Calls, call =>
        {
            Assert.StartsWith($"https://students.example.test/prefix/api/students/{Student}/tutoring/", call.Uri.AbsoluteUri);
            Assert.Equal("account-canary", call.Headers["X-Ruoyu-Account-Id"]);
            Assert.False(call.Headers.ContainsKey("Authorization"));
            Assert.DoesNotContain("private", call.Body);
        });
        Assert.Contains("\"status\":\"completed\"", f.Archive.Calls.Last().Body);
        Assert.Contains("\"answer\":\"answer\"", f.Archive.Calls.Last().Body);
    }

    [Theory]
    [InlineData(200, "Geometry")]
    [InlineData(503, null)]
    [InlineData(404, null)]
    public async Task FirstAnswerReturnsBeforeNamingAndOnlyTextEvidenceGoesToTheAgent(int status, string? expected)
    {
        using var f = Factory();
        using var client = f.CreateClient();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Archive.Respond = (req, _) =>
        {
            if (req.Method == HttpMethod.Post)
                return Task.FromResult(AiTutorFactory.Response(JsonSerializer.Serialize(new
                {
                    id = Execution, conversationId = Conversation, messages = new[]
                    {
                        new { role = "user", content = "figure", image = "data:image/png;base64,AQID" },
                        new { role = "user", content = "compare", image = "data:image/png;base64,BQYH" }
                    }
                })));
            var saved = AiTutorFactory.Response("", 204);
            if (req.RequestUri!.AbsolutePath.EndsWith("/progress"))
                saved.Headers.Add("X-Tutoring-Title-Requested", "1");
            else finished.TrySetResult();
            return Task.FromResult(saved);
        };
        f.Handler.Respond = async (req, ct) =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("/chat")) return Sse();
            started.TrySetResult();
            await release.Task.WaitAsync(ct);
            return AiTutorFactory.Response("""{"title":"Geometry"}""", status);
        };
        using var chat = Request("chat?studentId=" + Student, HttpMethod.Post,
            """{"model":"m1","messages":[{"role":"user","content":"figure"}]}""");
        using var response = await client.SendAsync(chat).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains("event: done", await response.Content.ReadAsStringAsync());
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(finished.Task.IsCompleted);
        var title = f.Handler.Calls.Last();
        Assert.Equal("/prefix/api/v1/tutoring/title", title.Uri.AbsolutePath);
        Assert.DoesNotContain("base64", title.Body);
        Assert.DoesNotContain("Trusted student", title.Body);
        Assert.DoesNotContain(Conversation, title.Body);
        Assert.False(title.Headers.ContainsKey("X-Ruoyu-Account-Id"));
        Assert.False(title.Headers.ContainsKey("Authorization"));
        using var json = JsonDocument.Parse(title.Body);
        var input = json.RootElement;
        Assert.Equal("m1", input.GetProperty("model").GetString());
        Assert.Equal("answer", input.GetProperty("answer").GetString());
        Assert.Equal(2, input.GetProperty("imageCount").GetInt32());
        Assert.Equal(new[] { "figure", "compare" }, input.GetProperty("captions").EnumerateArray().Select(x => x.GetString()));
        release.TrySetResult();
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var update = f.Archive.Calls.Last();
        Assert.EndsWith($"/students/{Student}/tutoring/conversations/{Conversation}/title", update.Uri.AbsolutePath);
        Assert.Equal("account-canary", update.Headers["X-Ruoyu-Account-Id"]);
        using var result = JsonDocument.Parse(update.Body);
        Assert.Equal(expected, result.RootElement.GetProperty("title").GetString());
        Assert.Equal(Execution, result.RootElement.GetProperty("executionId").GetString());
    }

    [Fact]
    public async Task HistoryProjectsPendingTitleWithoutPrivateJobFields()
    {
        using var f = Factory();
        using var client = f.CreateClient();
        f.Archive.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response(JsonSerializer.Serialize(new[]
            { new { id = Conversation, title = "first", createdAt = "then", updatedAt = "now",
                titlePending = true, titleExecutionId = Execution } })));
        using var request = Request("conversations?studentId=" + Student);
        using var response = await client.SendAsync(request);
        var json = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"titlePending\":true", json);
        Assert.DoesNotContain(Execution, json);
    }

    [Fact]
    public async Task HistoryDoesNotNeedTutorAndMissingTutorStillRetainsQuestion()
    {
        using var f = Factory(); f.Url = null;
        using var client = f.CreateClient();
        using var chat = Request("chat?studentId=" + Student, HttpMethod.Post, """{"messages":[{"role":"user","content":"question"}]}""");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.SendAsync(chat)).StatusCode);
        Assert.Contains("AGENT_UNAVAILABLE", f.Archive.Calls.Last().Body);
        f.Archive.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("[]"));
        using var list = Request("conversations?studentId=" + Student);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(list)).StatusCode);
        Assert.Empty(f.Handler.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TruncatedOrFencedOutputNeverSignalsDone(bool truncated)
    {
        using var f = Factory(); using var client = f.CreateClient();
        var original = f.Archive.Respond!;
        f.Archive.Respond = (req, ct) => !truncated && req.Method == HttpMethod.Put
            ? Task.FromResult(AiTutorFactory.Response("{}", 409)) : original(req, ct);
        f.Handler.Respond = (_, _) => Task.FromResult(truncated
            ? AiTutorFactory.Response("event: text\ndata: {\"text\":\"partial\"}\n\n", media: "text/event-stream") : Sse());
        using var chat = Request("chat?studentId=" + Student, HttpMethod.Post, """{"messages":[{"role":"user","content":"question"}]}""");
        using var response = await client.SendAsync(chat);
        var events = await response.Content.ReadAsStringAsync();
        Assert.Contains("event: error", events); Assert.DoesNotContain("event: done", events);
        if (truncated) Assert.Contains("\"status\":\"failed\"", f.Archive.Calls.Last().Body);
    }

    [Fact]
    public async Task ArchiveAdmissionFailureNeverForwardsTheQuestion()
    {
        using var f = Factory(); using var client = f.CreateClient();
        f.Archive.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{}", 503));
        using var chat = Request("chat?studentId=" + Student, HttpMethod.Post, """{"messages":[{"role":"user","content":"question"}]}""");
        using var result = await client.SendAsync(chat);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, result.StatusCode);
        Assert.Empty(f.Handler.Calls);
    }

    [Fact]
    public async Task StopInStudiaCancelsTheStatelessAgentWhileAwaitingHeaders()
    {
        using var f = Factory(); using var client = f.CreateClient();
        var original = f.Archive.Respond!;
        f.Archive.Respond = (req, ct) => req.Method == HttpMethod.Put
            ? Task.FromResult(AiTutorFactory.Response("{}", 409)) : original(req, ct);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Handler.Respond = async (_, ct) =>
        {
            using var registration = ct.Register(() => cancelled.TrySetResult());
            await Task.Delay(Timeout.Infinite, ct);
            return Sse();
        };
        using var chat = Request("chat?studentId=" + Student, HttpMethod.Post, """{"messages":[{"role":"user","content":"question"}]}""");
        using var result = await client.SendAsync(chat).WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(HttpStatusCode.Conflict, result.StatusCode);
        Assert.True(cancelled.Task.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task ReconnectReadsOnlyTheAuthorizedExecutionAndRelaysEvents()
    {
        using var f = Factory(); using var client = f.CreateClient();
        var path = $"executions/{Execution}/events";
        using var forbidden = Request(path + "?studentId=other");
        using var denied = await client.SendAsync(forbidden);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode); Assert.Empty(f.Archive.Calls);
        f.Archive.Respond = (_, _) => Task.FromResult(Sse());
        using var read = Request(path + "?studentId=" + Student);
        using var response = await client.SendAsync(read);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("event: text", await response.Content.ReadAsStringAsync());
        var call = Assert.Single(f.Archive.Calls);
        Assert.EndsWith(path, call.Uri.AbsolutePath); Assert.Equal(HttpMethod.Get, call.Original.Method);
        Assert.False(call.Headers.ContainsKey("X-Ruoyu-Learning-Token"));
        Assert.Equal("account-canary", call.Headers["X-Ruoyu-Account-Id"]);
    }

    [Fact]
    public async Task ScopedSubmissionForwardsClientIdAndBusyOutcome()
    {
        var id = Guid.NewGuid().ToString("D");
        using var f = Factory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => {
            var result = AiTutorFactory.Response("{\"error\":{\"code\":\"UPSTREAM_BUSY\",\"message\":\"busy\"}}", 503);
            result.Headers.Add("X-Execution-Id", id); result.Headers.Add("X-Conversation-Id", Conversation);
            return Task.FromResult(result);
        };
        using var write = Request("chat?studentId=" + Student, HttpMethod.Post, "{\"messages\":[{\"role\":\"user\",\"content\":\"question\"}]}");
        write.Headers.Add("X-Client-Execution-Id", id);
        using var response = await client.SendAsync(write);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("UPSTREAM_BUSY", await response.Content.ReadAsStringAsync());
        Assert.Equal(id, f.Archive.Calls.First().Headers["X-Client-Execution-Id"]);
        Assert.Contains("UPSTREAM_BUSY", f.Archive.Calls.Last().Body);
    }

    [Fact]
    public async Task LeavingAfterUploadKeepsTheOptedInProviderRequestAliveUntilItFinishes()
    {
        using var f = Factory(); using var client = f.CreateClient();
        var entered = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Handler.Respond = async (_, ct) =>
        {
            entered.SetResult(ct);
            await finish.Task.WaitAsync(ct);
            return Sse();
        };
        using var request = Request("chat?studentId=" + Student, HttpMethod.Post, "{\"messages\":[{\"role\":\"user\",\"content\":\"question\"}]}");
        request.Headers.Add("X-Client-Execution-Id", Guid.NewGuid().ToString("D"));
        using var viewer = new CancellationTokenSource();
        var pending = client.SendAsync(request, viewer.Token);
        try
        {
            var provider = await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await viewer.CancelAsync();
            Assert.False(provider.IsCancellationRequested);
            Assert.Single(f.Handler.Calls);
        }
        finally
        {
            finish.TrySetResult();
            try { using var response = await pending.WaitAsync(TimeSpan.FromSeconds(5)); }
            catch (OperationCanceledException) when (viewer.IsCancellationRequested) { }
        }
    }

    private static string MemoryBody() => JsonSerializer.Serialize(new
    {
        id = Memory, content = "Known preference", kind = "fact", provenance = "conversation",
        sourceConversationId = Conversation, sourcePosition = 0, sourceQuote = "preference", version = 1,
        updatedAt = "2026-11-02T00:00:00.000Z", secret = "must-not-forward"
    });

    [Theory]
    [InlineData("memories", "GET", null)]
    [InlineData("memories/44444444-4444-4444-4444-444444444444", "PUT", "{\"content\":\"new\",\"kind\":\"fact\",\"version\":1}")]
    [InlineData("memories/44444444-4444-4444-4444-444444444444", "DELETE", "{\"version\":1}")]
    public async Task Memories_RequireStudentAssociationBeforeProvider(string path, string method, string? body)
    {
        using var f = Factory(); using var client = f.CreateClient();
        using var request = Request(path + "?studentId=other", new HttpMethod(method), body);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode); Assert.Empty(f.Handler.Calls);
    }

    [Fact]
    public async Task Memories_ProjectResponsesAndVersionedWritesWithoutBrowserIdentity()
    {
        using var f = Factory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("[" + MemoryBody() + "]"));
        using var read = Request("memories?studentId=" + Student);
        using var listed = await client.SendAsync(read);
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        var text = await listed.Content.ReadAsStringAsync(); Assert.DoesNotContain("must-not-forward", text); Assert.Contains("sourceQuote", text);
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response(MemoryBody()));
        using var write = Request("memories/" + Memory + "?studentId=" + Student, HttpMethod.Put,
            "{\"content\":\" updated \",\"kind\":\"inference\",\"version\":1,\"owner\":\"forged\",\"studentContext\":{\"name\":\"forged\"}}");
        using var saved = await client.SendAsync(write); Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var call = f.Handler.Calls.Last();
        Assert.EndsWith("api/v1/tutoring/memories/" + Memory, call.Uri.ToString());
        Assert.False(call.Headers.ContainsKey("Cookie")); Assert.False(call.Headers.ContainsKey("Authorization")); Assert.StartsWith("ruoyu:student:", call.Headers["X-Agent-Owner"]);
        using var body = JsonDocument.Parse(call.Body);
        Assert.Equal(3, body.RootElement.EnumerateObject().Count()); Assert.Equal("updated", body.RootElement.GetProperty("content").GetString());
        Assert.DoesNotContain("forged", call.Body);
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{\"ok\":true}"));
        using var delete = Request("memories/" + Memory + "?studentId=" + Student, HttpMethod.Delete, "{\"version\":1,\"owner\":\"forged\"}");
        using var removed = await client.SendAsync(delete); Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Equal("{\"version\":1}", f.Handler.Calls.Last().Body);
    }

    [Theory]
    [InlineData("{\"version\":\"1\"}")]
    [InlineData("{\"version\":0}")]
    [InlineData("{\"version\":1,\"content\":\"\",\"kind\":\"fact\"}")]
    [InlineData("{\"version\":1,\"content\":\"new\",\"kind\":\"unknown\"}")]
    public async Task Memories_RejectInvalidEditsBeforeProvider(string body)
    {
        using var f = Factory(); using var client = f.CreateClient();
        using var request = Request("memories/" + Memory + "?studentId=" + Student, HttpMethod.Put, body);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.Empty(f.Handler.Calls);
    }

    [Fact]
    public async Task Memories_StaleWriteReturnsSafeConflict()
    {
        using var f = Factory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{\"error\":{\"code\":\"MEMORY_CHANGED\",\"message\":\"private-upstream-canary\"}}", (int)HttpStatusCode.Conflict));
        using var request = Request("memories/" + Memory + "?studentId=" + Student, HttpMethod.Delete, "{\"version\":1}");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode); Assert.DoesNotContain("canary", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Memories_OversizedProviderStateIsRejected()
    {
        using var f = Factory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("[" + MemoryBody() + "]" + new string(' ', 512 * 1024)));
        using var request = Request("memories?studentId=" + Student);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task Chat_UsesTrustedBackgroundWithoutProviderStateWithoutForwardingBrowserIdentity()
    {
        using var f = Factory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(Sse());
        using var request = Request("chat?studentId=" + Student, HttpMethod.Post,
            "{\"messages\":[{\"role\":\"user\",\"content\":\"question\"}],\"reasoning\":true,\"conversationId\":\"" + Conversation + "\",\"studentContext\":{\"displayName\":\"forged\",\"grade\":12},\"owner\":\"forged\"}");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Conversation, response.Headers.GetValues("X-Conversation-Id").Single());
        Assert.False(response.Headers.Contains("X-Secret"));
        var call = Assert.Single(f.Handler.Calls);
        Assert.False(call.Headers.ContainsKey("X-Agent-Owner"));
        Assert.False(call.Headers.ContainsKey("Authorization")); Assert.False(call.Headers.ContainsKey("Cookie"));
        Assert.Equal("text/event-stream", call.Headers["Accept"]);
        Assert.Equal("https://provider.example.test/prefix/api/v1/tutoring/chat", call.Uri.ToString());
        using var json = JsonDocument.Parse(call.Body);
        Assert.Equal("Trusted student", json.RootElement.GetProperty("studentContext").GetProperty("displayName").GetString());
        Assert.Equal(7, json.RootElement.GetProperty("studentContext").GetProperty("grade").GetInt32());
        Assert.Equal("初中一年级", json.RootElement.GetProperty("studentContext").GetProperty("gradeName").GetString());
        Assert.False(json.RootElement.TryGetProperty("conversationId", out _));
        Assert.DoesNotContain("forged", call.Body);
    }

    [Theory]
    [InlineData("chat?studentId=other", "POST", "{\"messages\":[{\"role\":\"user\",\"content\":\"x\"}]}")]
    [InlineData("conversations", "GET", null)]
    [InlineData("conversations?studentId=other", "GET", null)]
    [InlineData("executions/33333333-3333-3333-3333-333333333333/stop?studentId=other", "POST", "{}")]
    [InlineData("executions/33333333-3333-3333-3333-333333333333/resume?studentId=other", "POST", "{}")]
    public async Task StateAndChat_DenyUnownedStudentsBeforeProvider(string path, string method, string? body)
    {
        using var f = Factory(); using var client = f.CreateClient();
        using var request = Request(path, new HttpMethod(method), body);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode); Assert.Empty(f.Handler.Calls);
    }

    [Fact]
    public async Task History_ProjectsFieldsAndRechecksRevokedAccess()
    {
        using var f = Factory(); using var client = f.CreateClient();
        f.Archive.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("[{\"id\":\"" + Conversation + "\",\"title\":\"Question\",\"createdAt\":\"2026-11-02T00:00:00Z\",\"updatedAt\":\"2026-11-02T00:00:00Z\",\"secret\":\"do-not-forward\"}]"));
        using var response = await client.SendAsync(Request("conversations?studentId=" + Student));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("do-not-forward", await response.Content.ReadAsStringAsync());
        Assert.EndsWith("/conversations", Assert.Single(f.Archive.Calls).Uri.ToString());
        f.Students.Clear();
        using var denied = await client.SendAsync(Request("conversations?studentId=" + Student));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode); Assert.Single(f.Archive.Calls);
    }

    [Fact]
    public async Task ExecutionStatePreservesMultiImageInputsAndRejectsInvalidBatches()
    {
        using var f = Factory(); using var client = f.CreateClient();
        const string fields = "\"id\":\"" + Execution + "\",\"conversationId\":\"" + Conversation + "\",\"status\":\"interrupted\",\"answer\":\"partial\",\"updatedAt\":\"now\"";
        const string inputs = "[{\"role\":\"user\",\"content\":\"\",\"image\":\"data:image/png;base64,AAAA\",\"secret\":\"drop\"},{\"role\":\"user\",\"content\":\"Both\",\"image\":\"data:image/png;base64,BBBB\"}]";
        f.Archive.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{" + fields + ",\"inputs\":" + inputs + "}"));
        using var response = await client.SendAsync(Request($"executions/{Execution}?studentId={Student}", HttpMethod.Get));
        Assert.Equal(200, (int)response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        using var body = JsonDocument.Parse(text);
        Assert.Equal(2, body.RootElement.GetProperty("inputs").GetArrayLength());
        Assert.DoesNotContain("secret", text);
        foreach (var invalid in new[] { "[]", "{}", "[{\"role\":\"assistant\",\"content\":\"forged\"}]" })
        {
            f.Archive.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{" + fields + ",\"inputs\":" + invalid + "}"));
            using var rejected = await client.SendAsync(Request($"executions/{Execution}?studentId={Student}", HttpMethod.Get));
            Assert.Equal(502, (int)rejected.StatusCode);
        }
    }

    [Theory]
    [InlineData("conversations")]
    [InlineData("conversations/" + Conversation)]
    public async Task ConversationHistory_RejectsDeletionWithoutContactingProvider(string path)
    {
        using var f = Factory(); using var client = f.CreateClient();
        using var request = Request(path + "?studentId=" + Student, HttpMethod.Delete);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Empty(f.Archive.Calls);
        f.Mistakes.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Resume_ProjectsTrustedBackgroundAndUsesFixedExecutionPath()
    {
        using var f = Factory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(Sse());
        var next = Guid.NewGuid().ToString("D");
        using var request = Request($"executions/{Execution}/resume?studentId={Student}", HttpMethod.Post, "{\"studentContext\":{\"grade\":12},\"messages\":[]}");
        request.Headers.Add("X-Client-Execution-Id", next);
        using var response = await client.SendAsync(request);
        Assert.Equal(next, f.Archive.Calls.First().Headers["X-Client-Execution-Id"]);
        Assert.Equal(next, response.Headers.GetValues("X-Execution-Id").Single());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var call = Assert.Single(f.Handler.Calls);
        Assert.EndsWith($"/executions/{Execution}/resume", f.Archive.Calls.First().Uri.ToString());
        Assert.EndsWith("/api/v1/tutoring/chat", call.Uri.ToString());
        using var body = JsonDocument.Parse(call.Body);
        Assert.Equal("question", body.RootElement.GetProperty("messages")[0].GetProperty("content").GetString());
        Assert.Equal(7, body.RootElement.GetProperty("studentContext").GetProperty("grade").GetInt32());
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData("application/x-ndjson")]
    public async Task ScopedChat_DoesNotDowngradeSse(string media)
    {
        using var f = Factory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("partial", media: media));
        using var response = await client.SendAsync(Request("chat?studentId=" + Student, HttpMethod.Post, "{\"messages\":[{\"role\":\"user\",\"content\":\"x\"}]}"));
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task History_AllowsSavedAnswerBeyondTheRequestBudgetWithoutDroppingImages()
    {
        using var f = Factory(); using var client = f.CreateClient();
        var firstImage = "data:image/png;base64," + new string('A', 5_000_000);
        var secondImage = "data:image/png;base64," + new string('B', 3_380_000);
        var payload = JsonSerializer.Serialize(new { id = Conversation, title = "Images", createdAt = "2026-11-02", updatedAt = "2026-11-02",
            messages = new object[] { new { role = "user", content = "one", image = firstImage }, new { role = "assistant", content = "first" },
                new { role = "user", content = "two", image = secondImage }, new { role = "assistant", content = new string('x', 20_000) } } });
        Assert.True(Encoding.UTF8.GetByteCount(payload) > 8 * 1024 * 1024);
        f.Archive.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response(payload));
        using var response = await client.SendAsync(Request($"conversations/{Conversation}?studentId={Student}"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(firstImage, json.RootElement.GetProperty("messages")[0].GetProperty("image").GetString());
        Assert.Equal(secondImage, json.RootElement.GetProperty("messages")[2].GetProperty("image").GetString());
    }

    [Fact]
    public async Task AgentFailureRetainsStudiaExecutionIdentityForRecovery()
    {
        using var f = Factory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) =>
        {
            var response = AiTutorFactory.Response("{\"error\":{\"code\":\"LLM_UNAVAILABLE\",\"message\":\"Unavailable\"}}", 502);
            response.Headers.Add("X-Conversation-Id", Conversation); response.Headers.Add("X-Execution-Id", Execution);
            return Task.FromResult(response);
        };
        using var response = await client.SendAsync(Request("chat?studentId=" + Student, HttpMethod.Post, "{\"messages\":[{\"role\":\"user\",\"content\":\"x\"}]}"));
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal(Execution, response.Headers.GetValues("X-Execution-Id").Single());
    }
}
