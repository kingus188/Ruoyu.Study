using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Services;

/// <summary>Bounded, student-authorized JSON operations; no browser headers are forwarded.</summary>
public sealed class AiTutorStateClient(IHttpClientFactory factory, AiTutorOptions options, StudentAuthorizationService students, AiTutorCollectionClient collection)
{
    private const int MaximumStateBytes = 2 * AiTutorJson.MaxBytes + 64 * 1024;
    public Task<IActionResult> ClearConversationsAsync(HttpContext context)
        => ExecuteCoreAsync(context, "conversations", null, HttpMethod.Delete, false);

    public Task<IActionResult> ExecuteAsync(HttpContext context, string resource, Guid? id = null, bool stop = false)
        => ExecuteCoreAsync(context, resource, id, stop ? HttpMethod.Post : HttpMethod.Get, stop);

    private async Task<IActionResult> ExecuteCoreAsync(HttpContext context, string resource, Guid? id, HttpMethod method, bool stop)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var ct = timeout.Token;
        try
        {
            if (options.BaseAddress is null) return Error(503, "AI_TUTOR_UNAVAILABLE", "AI Tutor is not configured.");
            var student = await students.ResolveAsync(context.User, AiTutorStudentContext.RequestedId(context), ct);
            if (student is null) return StudentAuthorizationService.StudentForbidden();
            var path = "api/v1/tutoring/" + resource + (id.HasValue ? $"/{id.Value:D}" : "") + (stop ? "/stop" : "");
            if (resource == "conversations" && method == HttpMethod.Get) path += id.HasValue ? "?execution=true" : "?includeIncomplete=true";
            using var request = new HttpRequestMessage(method, new Uri(options.BaseAddress, path));
            request.Headers.Add("X-Agent-Owner", AiTutorStudentContext.Owner(student));
            request.Headers.Accept.ParseAdd("application/json");
            if (stop) request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            using var client = factory.CreateClient(AiTutorClient.HttpClientName);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!AiTutorJson.IsJson(response.Content.Headers.ContentType?.ToString(), response.Content.Headers.ContentEncoding)) return Upstream();
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var bytes = await AiTutorJson.ReadAsync(stream, response.Content.Headers.ContentLength, ct, MaximumStateBytes);
            if (bytes is null) return Upstream();
            using var json = AiTutorJson.Parse(bytes);
            var root = json.RootElement;
            if ((int)response.StatusCode != 200)
            {
                if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
                {
                    var code = AiTutorJson.String(error, "code");
                    var message = AiTutorJson.String(error, "message");
                    if (message is not null && code is not null && ((int)response.StatusCode == 404 && code is "CONVERSATION_NOT_FOUND" or "EXECUTION_NOT_FOUND"
                        || (int)response.StatusCode == 409 && code is "EXECUTION_BUSY" or "CONVERSATION_BUSY"
                        || (int)response.StatusCode == 503 && code == "CONVERSATIONS_UNAVAILABLE"))
                        return Error((int)response.StatusCode, code, message);
                }
                return Upstream();
            }
            var content = method == HttpMethod.Delete ? Cleared(root) : resource == "executions" ? Execution(root)
                : id.HasValue ? Conversation(root) : Array(root, Summary);
            if (id.HasValue && AiTutorJson.String(root, "id") != id.Value.ToString("D")) return Upstream();
            if (Encoding.UTF8.GetByteCount(content) > MaximumStateBytes) return Upstream();
            if (method == HttpMethod.Delete && options.CollectMistakes)
            {
                try { await collection.StopAsync(context, student.Id, ct); }
                catch (Exception ex) when (ex is AiTutorCollectionException or HttpRequestException or IOException or InvalidDataException or InvalidOperationException or KeyNotFoundException or FormatException or JsonException or OperationCanceledException)
                {
                    context.RequestAborted.ThrowIfCancellationRequested();
                    return Error(502, "QUESTION_STOP_FAILED", "会话历史已清空，后台错题任务的停止状态未确认，请重试清空。");
                }
            }
            ct.ThrowIfCancellationRequested();
            return Json(200, content);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { return Error(504, "AI_TUTOR_TIMEOUT", "AI Tutor timed out."); }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or DecoderFallbackException)
        { context.RequestAborted.ThrowIfCancellationRequested(); return Upstream(); }
    }

    private static string Cleared(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("deletedCount", out var count)
            || count.ValueKind != JsonValueKind.Number || !count.TryGetInt64(out var value) || value < 0) throw new JsonException();
        return JsonSerializer.Serialize(new { deletedCount = value });
    }

    private static string Fields(JsonElement root, params string[] names)
    {
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException();
        var fields = new Dictionary<string, string>();
        foreach (var name in names) fields[name] = AiTutorJson.String(root, name) ?? throw new JsonException();
        return Encoding.UTF8.GetString(AiTutorJson.Serialize(fields, limit: MaximumStateBytes, escapeUnicode: false) ?? throw new JsonException());
    }

    private static void Id(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException();
        if (!Guid.TryParseExact(AiTutorJson.String(root, name), "D", out var id) || id == Guid.Empty) throw new JsonException();
    }

    private static string Summary(JsonElement root)
    {
        Id(root, "id");
        return Fields(root, "id", "title", "createdAt", "updatedAt");
    }

    private static string Array(JsonElement value, Func<JsonElement, string> project)
        => value.ValueKind == JsonValueKind.Array ? "[" + string.Join(",", value.EnumerateArray().Select(project)) + "]" : throw new JsonException();

    private static string Conversation(JsonElement root)
    {
        var summary = Summary(root);
        if (!root.TryGetProperty("messages", out var messages)) throw new JsonException();
        var projected = Array(messages, Message);
        var execution = root.TryGetProperty("execution", out var current) && current.ValueKind != JsonValueKind.Null ? ",\"execution\":" + Execution(current) : "";
        var operation = "";
        if (root.TryGetProperty("questionOperationId", out _)) { Id(root, "questionOperationId"); operation = ",\"questionOperationId\":" + JsonSerializer.Serialize(AiTutorJson.String(root, "questionOperationId")); }
        return summary[..^1] + ",\"messages\":" + projected + execution + operation + "}";
    }

    private static string Execution(JsonElement root)
    {
        Id(root, "id"); Id(root, "conversationId");
        if (AiTutorJson.String(root, "status") is not ("running" or "completed" or "interrupted" or "cancelled" or "failed")) throw new JsonException();
        var fields = Fields(root, "id", "conversationId", "status", "answer", "updatedAt");
        var code = AiTutorJson.String(root, "errorCode");
        var input = root.TryGetProperty("input", out var message) && message.ValueKind != JsonValueKind.Null ? ",\"input\":" + Message(message) : "";
        var inputs = "";
        if (root.TryGetProperty("inputs", out var batch))
        {
            if (batch.ValueKind != JsonValueKind.Array || batch.GetArrayLength() is < 1 or > 9
                || batch.EnumerateArray().Any(turn => turn.ValueKind != JsonValueKind.Object || AiTutorJson.String(turn, "role") != "user")) throw new JsonException();
            inputs = ",\"inputs\":" + Array(batch, Message);
        }
        return fields[..^1] + ",\"errorCode\":" + JsonSerializer.Serialize(code) + input + inputs + "}";
    }

    private static string Message(JsonElement message)
    {
        if (message.ValueKind != JsonValueKind.Object || AiTutorJson.String(message, "role") is not ("user" or "assistant")) throw new JsonException();
        var metadata = "";
        if (message.TryGetProperty("meta", out var meta))
        {
            var position = message.GetProperty("position");
            if (!position.TryGetInt32(out var index) || index is < 0 or > 79) throw new JsonException();
            metadata = ",\"position\":" + index + ",\"meta\":" + JsonSerializer.Serialize(AiTutorQuestionMeta.Project(meta));
        }
        if (message.TryGetProperty("image", out _))
        {
            var image = AiTutorJson.String(message, "image");
            if (image is null || AiTutorJson.CodePoints(image) > 6_000_000 || !(image.StartsWith("data:image/jpeg;base64,", StringComparison.Ordinal)
                || image.StartsWith("data:image/png;base64,", StringComparison.Ordinal) || image.StartsWith("data:image/webp;base64,", StringComparison.Ordinal))) throw new JsonException();
            var projected = Fields(message, "role", "content", "image");
            return projected[..^1] + metadata + "}";
        }
        var fields = Fields(message, "role", "content");
        return fields[..^1] + metadata + "}";
    }

    private static ContentResult Json(int status, string content) => new() { StatusCode = status, ContentType = "application/json; charset=utf-8", Content = content };
    private static IActionResult Error(int status, string code, string message)
        => Json(status, "{\"error\":" + Encoding.UTF8.GetString(AiTutorJson.Serialize(new Dictionary<string, string> { ["code"] = code, ["message"] = message })!) + "}");
    private static IActionResult Upstream() => Error(502, "AI_TUTOR_UPSTREAM_ERROR", "AI Tutor returned an unavailable or invalid response.");
}
