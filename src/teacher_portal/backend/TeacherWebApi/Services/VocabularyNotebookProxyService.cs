using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;

namespace TeacherWebApi.Services;

/// <summary>
/// Credential-free Student notebook calls (ADR-0027). Success data is passed through; known
/// notebook errors keep their codes with fixed Chinese messages, anything else is 503.
/// </summary>
public sealed class VocabularyNotebookProxyService(HttpClient client)
{
    public async Task<IActionResult> SendAsync(HttpMethod method, string path, JsonObject? body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, "api/vocabulary/" + path);
            if (body != null) request.Content = JsonContent.Create(body);
            using var response = await client.SendAsync(request, ct);
            var data = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct)) as JsonObject;
            ct.ThrowIfCancellationRequested();
            var status = (int)response.StatusCode;
            if (status == 200 && data?["success"] is JsonValue success && success.TryGetValue<bool>(out var ok) && ok)
                return new OkObjectResult(new JsonObject { ["success"] = true, ["data"] = data["data"]?.DeepClone() });
            if (data?["code"] is JsonValue code && code.TryGetValue<string>(out var text))
            {
                var message = (status, text) switch
                {
                    (400, "VOCAB_NOTEBOOK_INVALID") => "单词或释义为空或过长",
                    (404, "VOCAB_NOTEBOOK_ITEM_NOT_FOUND") => "生词本里没有这个词",
                    (404, "VOCAB_NOTEBOOK_MEANING_NOT_FOUND") => "这条释义已不在词库中，请重新搜索",
                    (404, "VOCAB_STUDENT_NOT_FOUND") => "学生不存在",
                    (409, "VOCAB_NOTEBOOK_ITEM_NOT_REJECTED") => "这个词已不需要重新提交，请刷新",
                    (503, "VOCAB_CATALOG_UNAVAILABLE") => "词库暂时不可用，请重试",
                    _ => null,
                };
                if (message != null) return Error(status, text, message);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException
            or JsonException or InvalidOperationException or ArgumentException) { }
        return Error(503, "VOCAB_SERVICE_UNAVAILABLE", "词汇服务暂时不可用，请重试");
    }

    public static IActionResult Error(int status, string code, string message) =>
        new ObjectResult(new { success = false, errorCode = code, message }) { StatusCode = status };
}
