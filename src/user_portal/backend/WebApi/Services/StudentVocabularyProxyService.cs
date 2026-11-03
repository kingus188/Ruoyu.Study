using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Services;

namespace WebApi.Services;

/// <summary>Credential-free Student vocabulary adapter with stable public errors.</summary>
public sealed class StudentVocabularyProxyService(IHttpClientFactory clients)
{
    private static readonly HashSet<string> KnownCodes = new(StringComparer.Ordinal)
    {
        "VOCAB_BOOK_NOT_FOUND", "VOCAB_BOOK_DISABLED", "VOCAB_UNIT_NOT_FOUND",
        "VOCAB_PLAN_NOT_FOUND", "VOCAB_PLAN_ACTIVE_EXISTS", "VOCAB_PLAN_VERSION_CONFLICT",
        "VOCAB_PLAN_NOT_ACTIVE", "VOCAB_PLAN_FORBIDDEN", "VOCAB_PLAN_SCOPE_EMPTY",
        "VOCAB_CATALOG_UNAVAILABLE", "VOCAB_BOOK_ID_REQUIRED", "VOCAB_UNIT_IDS_INVALID",
        "VOCAB_DAILY_NEW_WORDS_INVALID", "VOCAB_VERSION_REQUIRED",
        "VOCAB_QUESTION_NOT_FOUND", "VOCAB_QUESTION_EXPIRED", "VOCAB_DAY_NOT_COMPLETED",
        "VOCAB_OPTION_INVALID", "VOCAB_LETTERS_INVALID", "VOCAB_MODE_INVALID", "VOCAB_LOCAL_DATE_INVALID",
        "VOCAB_TIMEZONE_INVALID", "VOCAB_ELAPSED_INVALID",
        "VOCAB_STUDENT_ID_INVALID", "VOCAB_STUDENT_NOT_FOUND", "VOCAB_PAGING_INVALID",
        "VOCAB_AUDIO_LOCKED", "VOCAB_AUDIO_UNAVAILABLE", "VOCAB_AUDIO_LOCALE_INVALID",
        "VOCAB_PLAN_IDS_INVALID", "VOCAB_STATISTICS_UNAVAILABLE", "VOCAB_REVIEW_QUERY_INVALID",
        "VOCAB_NOTEBOOK_INVALID", "VOCAB_NOTEBOOK_ITEM_NOT_FOUND", "VOCAB_NOTEBOOK_MEANING_NOT_FOUND",
        "VOCAB_NOTEBOOK_REMOVE_FORBIDDEN", "VOCAB_NOTEBOOK_ACTOR_INVALID", "VOCAB_NOTEBOOK_ITEM_NOT_REJECTED"
    };

    public async Task<(int Status, JsonObject Body)> SendAsync(
        HttpMethod method, string path, JsonObject? body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, "api/vocabulary/" + path);
            if (body != null) request.Content = HomeworkJsonParser.ToJsonContent(body);
            using var response = await clients.CreateClient("StudentVocabulary").SendAsync(request, ct);
            var status = (int)response.StatusCode;
            var parsed = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct)) as JsonObject;
            if (status == 200 && parsed?["success"] is JsonValue success
                && success.TryGetValue<bool>(out var ok) && ok && parsed.ContainsKey("data"))
                return (200, parsed);
            if (status == 500 && parsed?["code"]?.ToString() == "VOCAB_STATISTICS_UNAVAILABLE")
                return Error(503, "VOCAB_STATISTICS_UNAVAILABLE", "词汇统计暂时不可用，请重试");
            if (status is 400 or 403 or 404 or 409 or 410 or 422 or 503)
            {
                var code = parsed?["code"] is JsonValue value && value.TryGetValue<string>(out var text)
                    && text != null && KnownCodes.Contains(text) ? text : "VOCAB_INVALID_REQUEST";
                return Error(status, code, code switch
                {
                    "VOCAB_AUDIO_LOCKED" => "作答后才能听这道题的发音",
                    "VOCAB_AUDIO_UNAVAILABLE" => "发音暂不可用，请稍后再试",
                    "VOCAB_AUDIO_LOCALE_INVALID" => "发音口音无效",
                    "VOCAB_LETTERS_INVALID" => "填入的字母无效，请检查后重试",
                    "VOCAB_NOTEBOOK_INVALID" => "单词或释义为空或过长",
                    "VOCAB_NOTEBOOK_ITEM_NOT_FOUND" => "生词本里没有这个词",
                    "VOCAB_NOTEBOOK_MEANING_NOT_FOUND" => "这条释义已不在词库中，请重新搜索",
                    "VOCAB_NOTEBOOK_REMOVE_FORBIDDEN" => "老师加入的词只能由老师移除",
                    "VOCAB_NOTEBOOK_ITEM_NOT_REJECTED" => "这个词已不需要重新提交，请刷新",
                    _ => status switch
                    {
                        403 => "无权修改该词汇计划", 404 => "词书、单元或计划不存在",
                        503 => "词汇服务暂时不可用，请重试",
                        410 => "题目已过期，请重新获取下一题",
                        409 => "计划或当日要求已变化，请刷新后重试", 422 => "词书已停用，请重新选书",
                        _ => "计划参数或范围无效"
                    }
                });
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException or InvalidOperationException or ArgumentException) { }
        return Error(503, "VOCAB_UNAVAILABLE", "词汇服务暂时不可用，请重试");
    }

    public static (int Status, JsonObject Body) Error(int status, string code, string message)
        => (status, new JsonObject { ["success"] = false, ["errorCode"] = code, ["message"] = message });

    public static IActionResult ToResult((int Status, JsonObject Body) response)
        => new ObjectResult(response.Body) { StatusCode = response.Status };
}
