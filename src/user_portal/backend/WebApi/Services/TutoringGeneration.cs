using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.ServerSentEvents;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using static WebApi.Services.AiTutorChatClient;

namespace WebApi.Services;

/// <summary>Commit input in Studia, then use the existing private AI Tutor stateless SSE API.</summary>
public sealed class TutoringGeneration(IHttpClientFactory clients, TutoringRoute route, AiTutorOptions options,
    IHostApplicationLifetime lifetime, TutoringTitles titles)
{
    private sealed record Admission(Guid Id, Guid ConversationId, JsonElement Messages);

    internal async Task<IActionResult> ExecuteAsync(HttpContext http, StudentInfo student, byte[] input,
        Guid? proposed, Guid? retry, Guid? conversation, CancellationToken ct)
    {
        using var archive = clients.CreateClient(TutoringRoute.Client);
        var account = StudentAuthorizationService.GetAccountId(http.User);
        var path = retry.HasValue ? $"executions/{retry:D}/resume" : "chat";
        using var admission = route.Request(account, HttpMethod.Post, path, student);
        if (!retry.HasValue && proposed.HasValue) admission.Headers.Add("X-Client-Execution-Id", proposed.Value.ToString("D"));
        admission.Content = Json(input);
        using var response = await archive.SendAsync(admission, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            return (int)response.StatusCode switch
            {
                400 => Error(400, "INVALID_REQUEST", "Invalid question."),
                404 => Error(404, retry.HasValue ? "EXECUTION_NOT_FOUND" : "CONVERSATION_NOT_FOUND", "Record unavailable."),
                409 => Error(409, "CONVERSATION_BUSY", "Check the current execution before retrying."),
                413 => Error(413, "PAYLOAD_TOO_LARGE", "Start a new conversation."),
                _ => Unavailable()
            };
        }
        if (!AiTutorJson.IsJson(response.Content.Headers.ContentType?.ToString(), response.Content.Headers.ContentEncoding))
            return Unavailable();
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var bytes = await AiTutorJson.ReadAsync(stream, response.Content.Headers.ContentLength, ct, 2 * AiTutorJson.ChatBytes);
        if (bytes == null) return Unavailable();
        Admission? run;
        try { run = JsonSerializer.Deserialize<Admission>(bytes, JsonSerializerOptions.Web); }
        catch (JsonException) { return Unavailable(); }
        if (run == null || run.Id == Guid.Empty || run.ConversationId == Guid.Empty
            || conversation.HasValue && run.ConversationId != conversation
            || !retry.HasValue && proposed.HasValue && proposed != run.Id) return Unavailable();

        http.Response.Headers["X-Conversation-Id"] = run.ConversationId.ToString("D");
        http.Response.Headers["X-Execution-Id"] = run.Id.ToString("D");
        http.Response.Headers.CacheControl = "no-store, no-transform";
        http.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
        var answer = new StringBuilder();
        var status = "failed";
        string? code = "AGENT_ERROR";
        var failure = Error(502, "AI_TUTOR_UPSTREAM_ERROR", "Answer generation failed.");

        string? model = null;
        async Task<bool> Checkpoint(string state, string? error)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var update = route.Request(account, HttpMethod.Put, $"executions/{run.Id:D}/progress", student);
            string snapshot;
            lock (answer) snapshot = answer.ToString();
            update.Content = JsonContent.Create(new { status = state, answer = snapshot, errorCode = error });
            using var saved = await archive.SendAsync(update, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (saved.StatusCode == HttpStatusCode.Conflict) return false;
            if (saved.StatusCode != HttpStatusCode.NoContent) throw new HttpRequestException();
            if (state == "completed" && saved.Headers.TryGetValues("X-Tutoring-Title-Requested", out var requested)
                && requested.SequenceEqual(["1"]))
                titles.Schedule(account, Guid.ParseExact(student.Id, "D"), run.ConversationId, run.Id, run.Messages, snapshot, model);
            return true;
        }

        // An admitted operation is independent of the viewer. Studia fences writes after a stop.
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(lifetime.ApplicationStopping);
        budget.CancelAfter(TimeSpan.FromSeconds(290));
        using var gap = CancellationTokenSource.CreateLinkedTokenSource(budget.Token);
        gap.CancelAfter(options.ChatFirstOutputTimeout);
        try
        {
            if (options.BaseAddress == null)
            {
                code = "AGENT_UNAVAILABLE";
                failure = Error(503, "AI_TUTOR_UNAVAILABLE", "AI Tutor is not configured.");
            }
            else
            {
                using var agent = clients.CreateClient(AiTutorClient.HttpClientName);
                using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.BaseAddress, "api/v1/tutoring/chat"));
                request.Headers.Accept.ParseAdd("text/event-stream");
                request.Content = Json(AgentInput(run, student, input, out model));
                var generation = GenerateAsync(agent, request, http, answer, gap);
                try
                {
                    // Observe cross-instance stop even while waiting for provider headers.
                    using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
                    while (!generation.IsCompleted)
                    {
                        var tick = timer.WaitForNextTickAsync(gap.Token).AsTask();
                        if (await Task.WhenAny(tick, generation) == generation) break;
                        await tick;
                        if (!await Checkpoint("running", null))
                        {
                            await gap.CancelAsync();
                            break;
                        }
                    }
                }
                finally
                {
                    if (!generation.IsCompleted) await gap.CancelAsync();
                    await generation;
                }
                status = "completed";
                code = null;
            }
        }
        catch (OperationCanceledException)
        {
            status = "interrupted";
            code = "EXECUTION_TIMEOUT";
            failure = Error(504, "AI_TUTOR_TIMEOUT", "AI Tutor timed out.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.ServiceUnavailable or HttpStatusCode.TooManyRequests)
        {
            code = "UPSTREAM_BUSY";
            failure = Error(503, code, "AI Tutor is busy.");
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException or HttpRequestException
            or InvalidOperationException or KeyNotFoundException or FormatException or DecoderFallbackException) { }

        bool committed;
        try { committed = await Checkpoint(status, code); }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or IOException)
        {
            if (!http.Response.HasStarted) return Unavailable();
            await Send(http, "error", new { code = "ARCHIVE_UNAVAILABLE" });
            return new EmptyResult();
        }
        if (!committed || status != "completed")
        {
            if (!http.Response.HasStarted)
                return committed ? failure : Error(409, "EXECUTION_STATE_CHANGED", "Execution stopped.");
            await Send(http, "error", new { code = committed ? code : "EXECUTION_STOPPED" });
        }
        else await Send(http, "done", new { run.ConversationId, executionId = run.Id });
        return new EmptyResult();
    }

    private static byte[] AgentInput(Admission run, StudentInfo student, byte[] input, out string? model)
    {
        using var submitted = AiTutorJson.Parse(input);
        var messages = run.Messages;
        if (messages.ValueKind != JsonValueKind.Array || messages.GetArrayLength() is < 1 or > 80)
            throw new InvalidDataException();
        var turnSize = messages.EnumerateArray().Reverse().TakeWhile(m => AiTutorJson.String(m, "role") == "user").Count();
        if (turnSize is < 1 or > 9) throw new InvalidDataException();
        using var payload = new MemoryStream();
        using (var writer = new Utf8JsonWriter(payload))
        {
            writer.WriteStartObject();
            writer.WritePropertyName("messages");
            messages.WriteTo(writer);
            writer.WriteBoolean("reasoning", true);
            if (turnSize > 1) writer.WriteNumber("turnSize", turnSize);
            model = AiTutorJson.String(submitted.RootElement, "model");
            if (model != null) writer.WriteString("model", model);
            writer.WriteEndObject();
        }
        return AiTutorStudentContext.Add(payload.ToArray(), student) ?? throw new InvalidDataException();
    }

    private async Task GenerateAsync(HttpClient client, HttpRequestMessage request, HttpContext http, StringBuilder answer,
        CancellationTokenSource gap)
    {
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, gap.Token);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode != HttpStatusCode.OK ||
            !IsStream(response.Content.Headers.ContentType, response.Content.Headers.ContentEncoding, "text/event-stream"))
            throw new InvalidDataException();
        await using var stream = await response.Content.ReadAsStreamAsync(gap.Token);
        var size = 0;
        var decoder = new UTF8Encoding(false, true);
        await foreach (var item in SseParser.Create(stream, (_, data) => decoder.GetString(data)).EnumerateAsync(gap.Token))
        {
            gap.CancelAfter(options.ChatInactivityTimeout);
            using var data = JsonDocument.Parse(item.Data);
            if (item.EventType == "done" && data.RootElement.ValueKind == JsonValueKind.Object
                && !string.IsNullOrWhiteSpace(answer.ToString())) return;
            if (item.EventType is "error" or "done") throw new InvalidDataException();
            if (item.EventType is not ("text" or "reasoning")) continue;
            var text = data.RootElement.GetProperty("text").GetString() ?? throw new InvalidDataException();
            if (item.EventType == "text")
            {
                size += text.EnumerateRunes().Count();
                if (size > 20_000 || text.Contains('\0')) throw new InvalidDataException();
                lock (answer) answer.Append(text);
            }
            await Send(http, item.EventType, new { text });
        }
        throw new EndOfStreamException();
    }

    private static async Task Send(HttpContext http, string name, object value)
    {
        if (http.RequestAborted.IsCancellationRequested) return;
        if (!http.Response.HasStarted) http.Response.ContentType = "text/event-stream; charset=utf-8";
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted);
        wait.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await http.Response.WriteAsync($"event: {name}\ndata: {JsonSerializer.Serialize(value, JsonSerializerOptions.Web)}\n\n", wait.Token);
            await http.Response.Body.FlushAsync(wait.Token);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException) { http.Abort(); }
    }

    private static ByteArrayContent Json(byte[] bytes) => new(bytes)
        { Headers = { ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" } } };

    private static IActionResult Unavailable() => Error(503, "CONVERSATIONS_UNAVAILABLE", "Tutoring archive unavailable.");
}
