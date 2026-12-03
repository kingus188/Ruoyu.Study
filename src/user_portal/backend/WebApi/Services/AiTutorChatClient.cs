using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Services;

/// <summary>One transient operation owns upload, deadlines, streaming and cleanup.</summary>
public sealed class AiTutorChatClient(IHttpClientFactory factory, AiTutorOptions options, ILogger<AiTutorChatClient> logger,
    StudentAuthorizationService students, AiTutorLearningLeases learning)
{
    public async Task<IActionResult> ExecuteAsync(HttpContext context, Guid? resumeExecution = null, Guid? watchExecution = null)
    {
        using var total = new CancellationTokenSource(options.ChatTotalTimeout);
        using var first = new CancellationTokenSource(options.ChatFirstOutputTimeout);
        using var idle = new CancellationTokenSource();
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(total.Token, first.Token, idle.Token);
        using var viewer = context.RequestAborted.Register(operation.Cancel);
        var ct = operation.Token;
        var output = false;
        try
        {
            ct.ThrowIfCancellationRequested();
            if (options.BaseAddress is null) return Error(503, "AI_TUTOR_UNAVAILABLE", "AI Tutor is not configured.");
            var scoped = context.Request.Query.ContainsKey("studentId") || resumeExecution.HasValue || watchExecution.HasValue;
            var student = scoped ? await students.ResolveAsync(context.User, AiTutorStudentContext.RequestedId(context), ct) : null;
            if (scoped && student is null) return StudentAuthorizationService.StudentForbidden();
            var request = context.Request;
            if (watchExecution is Guid watching && student is not null)
            {
                using var read = new HttpRequestMessage(HttpMethod.Get, new Uri(options.BaseAddress, $"api/v1/tutoring/executions/{watching:D}/events"));
                read.Headers.Add("X-Agent-Owner", AiTutorStudentContext.Owner(student));
                read.Headers.Accept.ParseAdd("text/event-stream");
                return await RelayAsync(read, true, false, false, watching);
            }
            if (!AiTutorJson.IsJson(request.ContentType, request.Headers.ContentEncoding.SelectMany(x => (x ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))))
                return Error(415, "UNSUPPORTED_MEDIA_TYPE", "Use unencoded UTF-8 application/json.");
            var bytes = await AiTutorJson.ReadAsync(request.Body, request.ContentLength, ct, AiTutorJson.ChatBytes);
            if (bytes is null) return TooLarge();
            byte[]? body;
            bool reasoning;
            Guid? conversation = null;
            try
            {
                using var json = AiTutorJson.Parse(bytes);
                var invalid = json.RootElement.ValueKind != JsonValueKind.Object;
                reasoning = false;
                body = resumeExecution.HasValue ? "{}"u8.ToArray() : AiTutorJson.ChatRequest(json.RootElement, out invalid, out reasoning);
                if (!resumeExecution.HasValue && !invalid && Guid.TryParseExact(AiTutorJson.String(json.RootElement, "conversationId"), "D", out var id)) conversation = id;
                if (invalid) return Error(400, "INVALID_REQUEST", "Invalid AI Tutor request.");
                if (!scoped && json.RootElement.TryGetProperty("conversationId", out _)) return Error(400, "INVALID_REQUEST", "A student is required for a saved conversation.");
            }
            catch (Exception ex) when (ex is JsonException or DecoderFallbackException)
            { return Error(400, "INVALID_REQUEST", "Invalid AI Tutor request."); }
            if (body is null) return TooLarge();
            if (student is not null) body = AiTutorStudentContext.Add(body, student);
            if (body is null) return TooLarge();
            ct.ThrowIfCancellationRequested();
            var path = resumeExecution.HasValue ? $"api/v1/tutoring/executions/{resumeExecution.Value:D}/resume" : "api/v1/tutoring/chat";
            using var outbound = new HttpRequestMessage(HttpMethod.Post, new Uri(options.BaseAddress, path));
            var detached = false;
            if (student is not null)
            {
                if (request.Headers.TryGetValue("X-Client-Execution-Id", out var ids))
                {
                    if (ids.Count != 1 || !Guid.TryParseExact(ids[0], "D", out var proposed) || proposed.Version != 4 || (resumeExecution.HasValue && resumeExecution != proposed))
                        return Error(400, "INVALID_REQUEST", "Invalid execution ID.");
                    if (!resumeExecution.HasValue) outbound.Headers.Add("X-Client-Execution-Id", proposed.ToString("D"));
                    detached = true;
                }
                outbound.Headers.Add("X-Agent-Owner", AiTutorStudentContext.Owner(student));
                outbound.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
            }
            else
            {
                if (reasoning) outbound.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(NdjsonMedia));
                outbound.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/plain"));
            }
            outbound.Content = new ByteArrayContent(body);
            outbound.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
            // Keep an opted-in, fully uploaded turn and its bounded tool lease alive while
            // the viewer is away. Explicit stop uses the student-authorized execution route.
            if (detached) { viewer.Dispose(); ct.ThrowIfCancellationRequested(); }
            using var lease = student is null ? null : learning.ForRequest(outbound, context, student.Id, ct, conversation,
                resumeExecution.HasValue ? AiTutorLearningLeases.Operation.Resume : AiTutorLearningLeases.Operation.Chat);
            return await RelayAsync(outbound, scoped, reasoning, detached);
        }
        catch (Exception) when (context.RequestAborted.IsCancellationRequested)
        {
            // Caller cancellation takes precedence over all transport/timeout wrappers.
            if (output || context.Response.HasStarted) context.Abort();
            throw new OperationCanceledException(context.RequestAborted);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException || HasTimeout(ex))
        {
            context.RequestAborted.ThrowIfCancellationRequested();
            var timeout = total.IsCancellationRequested || first.IsCancellationRequested || idle.IsCancellationRequested || ex is OperationCanceledException || HasTimeout(ex);
            logger.LogWarning("AI Tutor chat failed: {Category}", timeout ? "timeout" : "upstream");
            if (output || context.Response.HasStarted)
            {
                context.Abort();
                return new EmptyResult();
            }
            context.Response.Headers.Remove("Content-Type");
            return timeout ? Error(504, "AI_TUTOR_TIMEOUT", "AI Tutor timed out.") : SafeUpstream();
        }
        finally
        {
            // Also stop pending upstream work when the downstream write/flush fails.
            await operation.CancelAsync();
            // Also honor cancellation racing a synchronous validation/error return.
            context.RequestAborted.ThrowIfCancellationRequested();
        }

        async Task<IActionResult> RelayAsync(HttpRequestMessage outbound, bool scoped, bool reasoning, bool detached, Guid? expected = null)
        {
            using var client = factory.CreateClient(AiTutorClient.HttpClientName);
            using var response = await client.SendAsync(outbound, HttpCompletionOption.ResponseHeadersRead, ct);
            var identity = new Dictionary<string, string>();
            if (scoped)
                foreach (var name in new[] { "X-Conversation-Id", "X-Execution-Id" })
                    if (response.Headers.TryGetValues(name, out var ids) && ids.Count() == 1 && Guid.TryParseExact(ids.Single(), "D", out var id) && id != Guid.Empty)
                        identity[name] = id.ToString("D");
            if (expected.HasValue && (int)response.StatusCode == 200 && (!identity.TryGetValue("X-Execution-Id", out var watched) || watched != expected.Value.ToString("D"))) return Upstream(ct);
            if (identity.Count == 2 && !context.RequestAborted.IsCancellationRequested)
                foreach (var pair in identity) context.Response.Headers[pair.Key] = pair.Value;
            if ((int)response.StatusCode != 200) return await PublicErrorAsync(response, ct);
            // A provider without reasoning support ignores the flag and still answers in plain text.
            var media = scoped ? IsStream(response.Content.Headers.ContentType, response.Content.Headers.ContentEncoding, "text/event-stream") ? "text/event-stream" : null
                : IsStream(response.Content.Headers.ContentType, response.Content.Headers.ContentEncoding, "text/plain") ? "text/plain"
                : reasoning && IsStream(response.Content.Headers.ContentType, response.Content.Headers.ContentEncoding, NdjsonMedia) ? NdjsonMedia : null;
            if (media is null) return Upstream(ct);
            if (scoped && identity.Count != 2) return Upstream(ct);
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            idle.CancelAfter(options.ChatInactivityTimeout);
            var target = context.Response;
            target.StatusCode = 200;
            target.ContentType = media + "; charset=utf-8";
            target.Headers.CacheControl = "no-store, no-transform";
            context.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
            var buffer = new byte[16 * 1024];
            while (true)
            {
                var read = await stream.ReadAsync(buffer, ct);
                ct.ThrowIfCancellationRequested();
                if (read == 0) break;
                first.CancelAfter(Timeout.InfiniteTimeSpan);
                idle.CancelAfter(options.ChatInactivityTimeout);
                // Copy bytes unchanged: transport reads may split a Unicode code point.
                output = true;
                if (!detached || !context.RequestAborted.IsCancellationRequested)
                {
                    try
                    {
                        await target.Body.WriteAsync(buffer.AsMemory(0, read), ct);
                        await target.Body.FlushAsync(ct);
                    }
                    catch (Exception ex) when (detached && context.RequestAborted.IsCancellationRequested && ex is IOException or OperationCanceledException) { }
                }
                // Progress delivered to the caller also refreshes the total budget: once bytes flow,
                // the total is a resettable per-gap ceiling instead of a wall clock over the answer.
                total.CancelAfter(options.ChatTotalTimeout);
            }
            ct.ThrowIfCancellationRequested();
            return new EmptyResult();
        }

    }

    private async Task<IActionResult> PublicErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (!AiTutorJson.IsJson(response.Content.Headers.ContentType?.ToString(), response.Content.Headers.ContentEncoding)) return Upstream(ct);
        if (response.Content.Headers.ContentLength > AiTutorJson.MaxBytes) return Upstream(ct);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var bytes = await AiTutorJson.ReadAsync(stream, response.Content.Headers.ContentLength, ct);
        if (bytes is null) return Upstream(ct);
        ct.ThrowIfCancellationRequested();
        try
        {
            using var json = AiTutorJson.Parse(bytes);
            if (json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
            {
                var code = AiTutorJson.String(error, "code"); var message = AiTutorJson.String(error, "message");
                var status = (int)response.StatusCode;
                if (message is not null && code is not null && (status == 400 && code is "INVALID_REQUEST" or "REQUEST_CANCELLED" or "MODEL_UNAVAILABLE"
                    || status == 503 && code == "UPSTREAM_BUSY" || status == 409 && code == "EXECUTION_ID_IN_USE"
                    || status == 413 && code == "PAYLOAD_TOO_LARGE" || status == 502 && code == "LLM_UNAVAILABLE"
                    || status == 404 && code is "CONVERSATION_NOT_FOUND" or "EXECUTION_NOT_FOUND"
                    || status == 409 && code is "CONVERSATION_BUSY" or "CONVERSATION_CONTEXT_MISMATCH" or "EXECUTION_BUSY" or "EXECUTION_CONTEXT_MISMATCH" or "EXECUTION_STATE_CHANGED"
                    || status == 429 && code is "LLM_DAILY_LIMIT" or "RATE_LIMITED")) return Error(status, code, message);
            }
        }
        catch (Exception ex) when (ex is JsonException or DecoderFallbackException) { }
        return Upstream(ct);
    }

    private const string NdjsonMedia = "application/x-ndjson";
    private static bool IsStream(MediaTypeHeaderValue? media, IEnumerable<string> encodings, string expected) => !encodings.Any() && media is not null
        && string.Equals(media.MediaType, expected, StringComparison.OrdinalIgnoreCase)
        && media.Parameters.All(p => p.Name.Equals("charset", StringComparison.OrdinalIgnoreCase) && (p.Value?.Trim('"').Equals("utf-8", StringComparison.OrdinalIgnoreCase) ?? false));
    private static bool HasTimeout(Exception ex) => ex is TimeoutException || ex.InnerException is not null && HasTimeout(ex.InnerException);
    private IActionResult Upstream(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        logger.LogWarning("AI Tutor chat failed: {Category}", "upstream");
        return SafeUpstream();
    }
    private static IActionResult SafeUpstream() => Error(502, "AI_TUTOR_UPSTREAM_ERROR", "AI Tutor returned an unavailable or invalid response.");
    private static IActionResult TooLarge() => Error(413, "PAYLOAD_TOO_LARGE", "AI Tutor chat request exceeds 128 MiB.");
    private static ContentResult Error(int status, string code, string message)
    {
        var body = AiTutorJson.Serialize(new Dictionary<string, string> { ["code"] = code, ["message"] = message }, escapeUnicode: false)!;
        return new ContentResult { StatusCode = status, ContentType = "application/json; charset=utf-8", Content = "{\"error\":" + Encoding.UTF8.GetString(body) + "}" };
    }
}
