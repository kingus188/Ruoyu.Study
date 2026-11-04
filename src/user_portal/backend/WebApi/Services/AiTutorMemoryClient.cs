using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Services;

/// <summary>Fixed-path, student-authorized memory operations with versioned writes.</summary>
public sealed class AiTutorMemoryClient(IHttpClientFactory factory, AiTutorOptions options, StudentAuthorizationService students)
{
    private const int MaximumBytes = 512 * 1024;

    public async Task<IActionResult> ExecuteAsync(HttpContext context, Guid? id = null)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var ct = timeout.Token;
        try
        {
            if (options.BaseAddress is null) return Error(503, "AI_TUTOR_UNAVAILABLE", "AI Tutor is not configured.");
            var student = await students.ResolveAsync(context.User, AiTutorStudentContext.RequestedId(context), ct);
            if (student is null) return StudentAuthorizationService.StudentForbidden();
            using var request = new HttpRequestMessage(new HttpMethod(context.Request.Method),
                new Uri(options.BaseAddress, "api/v1/tutoring/memories" + (id.HasValue ? $"/{id.Value:D}" : "")));
            request.Headers.Add("X-Agent-Owner", AiTutorStudentContext.Owner(student));
            request.Headers.Accept.ParseAdd("application/json");
            if (id.HasValue)
            {
                if (!AiTutorJson.IsJson(context.Request.ContentType, context.Request.Headers.ContentEncoding.Select(x => x!)))
                    return Error(415, "JSON_REQUIRED", "Please send JSON.");
                var input = await AiTutorJson.ReadAsync(context.Request.Body, context.Request.ContentLength, ct, 16 * 1024);
                if (input is null) return Error(413, "PAYLOAD_TOO_LARGE", "Memory input is too large.");
                using var document = AiTutorJson.Parse(input);
                var value = document.RootElement;
                if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty("version", out var version)
                    || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) || number <= 0) return Invalid();
                var fields = new Dictionary<string, object> { ["version"] = number };
                if (HttpMethods.IsPut(context.Request.Method))
                {
                    var content = AiTutorJson.String(value, "content"); var kind = AiTutorJson.String(value, "kind");
                    if (content is null || AiTutorJson.CodePoints(AiTutorJson.Trim(content)) is < 1 or > 400 || kind is not ("fact" or "inference")) return Invalid();
                    fields["content"] = AiTutorJson.Trim(content); fields["kind"] = kind;
                }
                request.Content = new StringContent(JsonSerializer.Serialize(fields), Encoding.UTF8, "application/json");
            }
            using var client = factory.CreateClient(AiTutorClient.HttpClientName);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!AiTutorJson.IsJson(response.Content.Headers.ContentType?.ToString(), response.Content.Headers.ContentEncoding)) return Upstream();
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var bytes = await AiTutorJson.ReadAsync(stream, response.Content.Headers.ContentLength, ct, MaximumBytes);
            if (bytes is null) return Upstream();
            using var json = AiTutorJson.Parse(bytes);
            var root = json.RootElement;
            if ((int)response.StatusCode != 200)
            {
                if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
                {
                    var code = AiTutorJson.String(error, "code");
                    if ((int)response.StatusCode == 404 && code == "MEMORY_NOT_FOUND") return Error(404, code, "Memory was not found.");
                    if ((int)response.StatusCode == 409 && code == "MEMORY_CHANGED") return Error(409, code, "Memory changed. Please refresh.");
                }
                return Upstream();
            }
            object result;
            if (!id.HasValue)
            {
                if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() > 50) return Upstream();
                result = root.EnumerateArray().Select(Project).ToArray();
            }
            else if (HttpMethods.IsDelete(context.Request.Method))
            {
                if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True) return Upstream();
                result = new { ok = true };
            }
            else
            {
                var memory = Project(root);
                if ((string)memory["id"]! != id.Value.ToString("D")) return Upstream();
                result = memory;
            }
            ct.ThrowIfCancellationRequested();
            var output = JsonSerializer.SerializeToUtf8Bytes(result);
            if (output.Length > MaximumBytes) return Upstream();
            return new ContentResult { StatusCode = 200, ContentType = "application/json; charset=utf-8", Content = Encoding.UTF8.GetString(output) };
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { return Error(504, "AI_TUTOR_TIMEOUT", "AI Tutor timed out."); }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or DecoderFallbackException)
        { context.RequestAborted.ThrowIfCancellationRequested(); return Upstream(); }
    }

    private static Dictionary<string, object?> Project(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException();
        var id = AiTutorJson.String(root, "id"); var content = AiTutorJson.String(root, "content");
        var kind = AiTutorJson.String(root, "kind"); var provenance = AiTutorJson.String(root, "provenance");
        var updated = AiTutorJson.String(root, "updatedAt");
        if (!Guid.TryParseExact(id, "D", out var guid) || guid == Guid.Empty || content is null || AiTutorJson.CodePoints(content) is < 1 or > 400
            || kind is not ("fact" or "inference") || provenance is not ("conversation" or "user-correction")
            || !DateTimeOffset.TryParse(updated, out _) || !root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) || number <= 0) throw new JsonException();
        var source = AiTutorJson.String(root, "sourceConversationId"); var quote = AiTutorJson.String(root, "sourceQuote");
        int? position = null;
        if (provenance == "conversation")
        {
            if (!Guid.TryParseExact(source, "D", out var sourceId) || sourceId == Guid.Empty || quote is null || AiTutorJson.CodePoints(quote) is < 1 or > 200
                || !root.TryGetProperty("sourcePosition", out var field) || field.ValueKind != JsonValueKind.Number || !field.TryGetInt32(out var index) || index < 0) throw new JsonException();
            position = index;
        }
        else { source = null; quote = null; }
        return new() { ["id"] = guid.ToString("D"), ["content"] = content, ["kind"] = kind, ["provenance"] = provenance,
            ["sourceConversationId"] = source, ["sourcePosition"] = position, ["sourceQuote"] = quote, ["version"] = number, ["updatedAt"] = updated };
    }

    private static IActionResult Error(int status, string code, string message) => new ObjectResult(new { error = new { code, message } }) { StatusCode = status };
    private static IActionResult Invalid() => Error(400, "INVALID_REQUEST", "Memory content, kind or version is invalid.");
    private static IActionResult Upstream() => Error(502, "AI_TUTOR_UPSTREAM_ERROR", "AI Tutor returned an unavailable or invalid response.");
}
