using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Services;

public sealed class AiTutorClient(IHttpClientFactory factory, AiTutorOptions options, ILogger<AiTutorClient> logger)
{
    internal const string HttpClientName = "AiTutor";

    internal static SocketsHttpHandler CreateHandler() => new()
    {
        UseCookies = false, AllowAutoRedirect = false, ConnectTimeout = AiTutorOptions.ConnectTimeout,
        AutomaticDecompression = DecompressionMethods.None, ActivityHeadersPropagator = null
    };

    public async Task<IActionResult> ExecuteAsync(HttpRequest request, bool solve)
    {
        using var deadline = new CancellationTokenSource(options.OperationTimeout);
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, request.HttpContext.RequestAborted);
        var ct = operation.Token;
        try
        {
            var result = await ExecuteCoreAsync(request, solve, ct);
            ct.ThrowIfCancellationRequested();
            return result;
        }
        catch (Exception) when (request.HttpContext.RequestAborted.IsCancellationRequested)
        {
            // Caller cancellation wins over transport wrappers and produces no replacement response/log.
            throw new OperationCanceledException(request.HttpContext.RequestAborted);
        }
        catch (Exception ex) when (deadline.IsCancellationRequested || ex is OperationCanceledException || HasTimeout(ex))
        {
            request.HttpContext.RequestAborted.ThrowIfCancellationRequested();
            logger.LogWarning("AI Tutor request failed: {Category}", "timeout");
            return Error(504, "AI_TUTOR_TIMEOUT", "AI Tutor timed out.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return Upstream(request.HttpContext.RequestAborted);
        }
    }

    private async Task<IActionResult> ExecuteCoreAsync(HttpRequest request, bool solve, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (options.BaseAddress is null) return Error(503, "AI_TUTOR_UNAVAILABLE", "AI Tutor is not configured.");
        if (!AiTutorJson.IsJson(request.ContentType, request.Headers.ContentEncoding.SelectMany(x => (x ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))))
            return Error(415, "UNSUPPORTED_MEDIA_TYPE", "Use unencoded UTF-8 application/json.");
        var bytes = await AiTutorJson.ReadAsync(request.Body, request.ContentLength, ct);
        if (bytes is null) return TooLarge();
        Dictionary<string, string>? fields;
        try { using var input = AiTutorJson.Parse(bytes); fields = AiTutorJson.Request(input.RootElement, solve); }
        catch (Exception ex) when (ex is JsonException or DecoderFallbackException) { return Invalid(); }
        if (fields is null) return Invalid();
        var body = AiTutorJson.Serialize(fields);
        if (body is null) return TooLarge();
        ct.ThrowIfCancellationRequested();
        using var outbound = new HttpRequestMessage(HttpMethod.Post, new Uri(options.BaseAddress, solve ? "api/v1/problems/solve" : "api/v1/problems/recognize"));
        outbound.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        outbound.Content = new ByteArrayContent(body);
        outbound.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
        using var client = factory.CreateClient(HttpClientName);
        using var response = await client.SendAsync(outbound, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!AiTutorJson.IsJson(response.Content.Headers.ContentType?.ToString(), response.Content.Headers.ContentEncoding)) return Upstream(ct);
        if (response.Content.Headers.ContentLength > AiTutorJson.MaxBytes) return Upstream(ct);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var responseBytes = await AiTutorJson.ReadAsync(stream, response.Content.Headers.ContentLength, ct);
        if (responseBytes is null) return Upstream(ct);
        ct.ThrowIfCancellationRequested();
        try
        {
            using var json = AiTutorJson.Parse(responseBytes);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return Upstream(ct);
            var status = (int)response.StatusCode;
            if (status == 200)
            {
                var result = new Dictionary<string, string>();
                if (solve)
                {
                    var answer = AiTutorJson.String(root, "answer"); var steps = AiTutorJson.String(root, "steps");
                    var points = AiTutorJson.String(root, "points");
                    if (answer is null || steps is null || points is null
                        || AiTutorJson.Trim(answer).Length == 0 || AiTutorJson.Trim(steps).Length == 0) return Upstream(ct);
                    result["answer"] = answer; result["steps"] = steps; result["points"] = points;
                }
                else
                {
                    var subject = AiTutorJson.String(root, "subject"); var question = AiTutorJson.String(root, "question");
                    if (subject is null || string.IsNullOrEmpty(question)) return Upstream(ct);
                    result["subject"] = subject; result["question"] = question;
                }
                return Json(200, AiTutorJson.Serialize(result, escapeUnicode: false)!);
            }
            if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
            {
                var code = AiTutorJson.String(error, "code"); var message = AiTutorJson.String(error, "message");
                var allowed = status == 400 && code is "INVALID_REQUEST" or "REQUEST_CANCELLED" or "MODEL_UNAVAILABLE"
                    || status == 413 && code == "PAYLOAD_TOO_LARGE"
                    || !solve && status == 422 && code == "PROBLEM_UNRECOGNIZED"
                    || status == 502 && (code == "LLM_UNAVAILABLE" || solve && code == "SOLVE_FAILED");
                if (allowed && code is not null && message is not null) return Error(status, code, message);
            }
            return Upstream(ct);
        }
        catch (Exception ex) when (ex is JsonException or DecoderFallbackException) { return Upstream(ct); }
    }

    private static readonly TimeSpan ModelsTimeout = TimeSpan.FromSeconds(10);
    private const int MaxModels = 50;
    private const int MaxModelLabel = 60;

    /// <summary>Read-only list of models a caller may pin with "model"; only ids and labels are forwarded.</summary>
    public async Task<IActionResult> ModelsAsync(HttpContext context)
    {
        using var deadline = new CancellationTokenSource(ModelsTimeout);
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, context.RequestAborted);
        var ct = operation.Token;
        try
        {
            if (options.BaseAddress is null) return Error(503, "AI_TUTOR_UNAVAILABLE", "AI Tutor is not configured.");
            using var outbound = new HttpRequestMessage(HttpMethod.Get, new Uri(options.BaseAddress, "api/v1/models"));
            outbound.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var client = factory.CreateClient(HttpClientName);
            using var response = await client.SendAsync(outbound, HttpCompletionOption.ResponseHeadersRead, ct);
            // Providers before model selection have no list and answer 404; that stays a safe upstream error.
            if ((int)response.StatusCode != 200 || !AiTutorJson.IsJson(response.Content.Headers.ContentType?.ToString(), response.Content.Headers.ContentEncoding)
                || response.Content.Headers.ContentLength > AiTutorJson.MaxBytes) return Upstream(ct);
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var bytes = await AiTutorJson.ReadAsync(stream, response.Content.Headers.ContentLength, ct);
            if (bytes is null) return Upstream(ct);
            ct.ThrowIfCancellationRequested();
            using var json = AiTutorJson.Parse(bytes);
            if (json.RootElement.ValueKind != JsonValueKind.Object || !json.RootElement.TryGetProperty("models", out var models)
                || models.ValueKind != JsonValueKind.Array || models.GetArrayLength() > MaxModels) return Upstream(ct);
            var items = new List<string>();
            foreach (var model in models.EnumerateArray())
            {
                if (model.ValueKind != JsonValueKind.Object) return Upstream(ct);
                var id = AiTutorJson.String(model, "id"); var label = AiTutorJson.String(model, "label");
                if (!AiTutorJson.IsModelId(id) || label is null || AiTutorJson.CodePoints(label) > MaxModelLabel) return Upstream(ct);
                items.Add(Encoding.UTF8.GetString(AiTutorJson.Serialize(new Dictionary<string, string> { ["id"] = id!, ["label"] = label }, escapeUnicode: false)!));
            }
            return new ContentResult { StatusCode = 200, ContentType = "application/json; charset=utf-8", Content = "{\"models\":[" + string.Join(",", items) + "]}" };
        }
        catch (Exception) when (context.RequestAborted.IsCancellationRequested)
        {
            throw new OperationCanceledException(context.RequestAborted);
        }
        catch (Exception ex) when (deadline.IsCancellationRequested || ex is OperationCanceledException || HasTimeout(ex))
        {
            logger.LogWarning("AI Tutor request failed: {Category}", "timeout");
            return Error(504, "AI_TUTOR_TIMEOUT", "AI Tutor timed out.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or DecoderFallbackException)
        {
            return Upstream(context.RequestAborted);
        }
    }

    private static bool HasTimeout(Exception ex) => ex is TimeoutException || ex.InnerException is not null && HasTimeout(ex.InnerException);
    private IActionResult Upstream(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        logger.LogWarning("AI Tutor request failed: {Category}", "upstream");
        return Error(502, "AI_TUTOR_UPSTREAM_ERROR", "AI Tutor returned an unavailable or invalid response.");
    }
    private static IActionResult Invalid() => Error(400, "INVALID_REQUEST", "Invalid AI Tutor request.");
    private static IActionResult TooLarge() => Error(413, "PAYLOAD_TOO_LARGE", "AI Tutor request exceeds 8 MiB.");
    private static ContentResult Json(int status, byte[] body) => new() { StatusCode = status, ContentType = "application/json; charset=utf-8", Content = Encoding.UTF8.GetString(body) };
    private static IActionResult Error(int status, string code, string message)
    {
        var fields = AiTutorJson.Serialize(new Dictionary<string, string> { ["code"] = code, ["message"] = message }, escapeUnicode: false)!;
        return new ContentResult { StatusCode = status, ContentType = "application/json; charset=utf-8", Content = "{\"error\":" + Encoding.UTF8.GetString(fields) + "}" };
    }
}
