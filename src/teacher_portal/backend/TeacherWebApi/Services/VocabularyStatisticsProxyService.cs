using System.Text.Json;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;

namespace TeacherWebApi.Services;

/// <summary>Credential-free Student statistics reads with validated DTOs and fixed errors.</summary>
public sealed class VocabularyStatisticsProxyService(HttpClient client)
{
    public async Task<IActionResult> ReadAsync(string path, Func<JsonNode?, JsonNode> project, CancellationToken ct)
    => await SendAsync(HttpMethod.Get, path, null, project, ct);

    public Task<IActionResult> PostAsync(string path, object body, Func<JsonNode?, JsonNode> project, CancellationToken ct) =>
        SendAsync(HttpMethod.Post, path, body, project, ct);

    /// <summary>Projected data, or null when the read failed for any reason other than cancellation.</summary>
    public async Task<JsonNode?> TryReadDataAsync(HttpMethod method, string path, object? body, Func<JsonNode?, JsonNode> project, CancellationToken ct) =>
        await SendAsync(method, path, body, project, ct) is OkObjectResult { Value: JsonObject result } ? result["data"]?.DeepClone() : null;

    private async Task<IActionResult> SendAsync(HttpMethod method, string path, object? body, Func<JsonNode?, JsonNode> project, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, "api/vocabulary/" + path);
            if (body != null) request.Content = JsonContent.Create(body);
            using var response = await client.SendAsync(request, ct);
            var data = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct)) as JsonObject;
            ct.ThrowIfCancellationRequested();
            if ((int)response.StatusCode == 200 && data?["success"] is JsonValue success
                && success.TryGetValue<bool>(out var ok) && ok && data.ContainsKey("data"))
                return new OkObjectResult(new JsonObject { ["success"] = true, ["data"] = project(data["data"]) });
            if (data?["success"] is JsonValue failure && failure.TryGetValue<bool>(out var failed) && !failed
                && data["code"] is JsonValue code && code.TryGetValue<string>(out var text))
            {
                var status = (int)response.StatusCode;
                if (status == 400 && text is "VOCAB_STUDENT_ID_INVALID" or "VOCAB_TIMEZONE_INVALID" or "VOCAB_PAGING_INVALID" or "VOCAB_PLAN_IDS_INVALID" or "VOCAB_PLAN_IDS_REQUIRED" or "VOCAB_PLAN_IDS_TOO_MANY"
                    or "VOCAB_WORD_VIEW_INVALID" or "VOCAB_WORD_QUERY_INVALID")
                    return Error(400, text, "统计参数无效");
                if (status == 403 && text == "VOCAB_PLAN_FORBIDDEN") return Error(403, text, "无权访问该学生的词汇统计");
                if (status == 404 && text is "VOCAB_STUDENT_NOT_FOUND" or "VOCAB_PLAN_NOT_FOUND") return Error(404, text, text == "VOCAB_PLAN_NOT_FOUND" ? "计划不存在" : "学生不存在");
                if (status == 503 && text is "VOCAB_CATALOG_UNAVAILABLE" or "VOCAB_STATISTICS_UNAVAILABLE")
                    return Error(503, text, "词汇统计暂时不可用，请重试");
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException
            or JsonException or InvalidOperationException or ArgumentException or FormatException or OverflowException) { }
        return Unavailable();
    }

    public static IActionResult Error(int status, string code, string message) =>
        new ObjectResult(new { success = false, errorCode = code, message }) { StatusCode = status };
    public static IActionResult Unavailable() => Error(503, "VOCAB_SERVICE_UNAVAILABLE", "词汇统计暂时不可用，请重试");
}
