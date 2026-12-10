using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/vocabulary/students/{studentId:guid}/screening")]
public sealed class VocabularyScreeningController(StudentAuthorizationService authorization, StudentVocabularyProxyService proxy) : ControllerBase
{
    public sealed record StartRequest(Guid TaskId, string? BookId, Guid? PreviousTaskId = null);
    public sealed record NextRequest(Guid? ReviewQuestionId);
    public sealed record AnswerRequest(Guid QuestionId, Guid? OptionId, bool Unknown, bool Skip);

    [HttpGet]
    public Task<IActionResult> CurrentAsync(Guid studentId, CancellationToken ct) =>
        SendAsync(studentId, HttpMethod.Get, "", null, ct);

    [HttpPost]
    public Task<IActionResult> StartAsync(Guid studentId, StartRequest input, CancellationToken ct)
    {
        if (input.TaskId == Guid.Empty || input.PreviousTaskId == Guid.Empty || string.IsNullOrWhiteSpace(input.BookId)) return Invalid();
        var body = new JsonObject { ["taskId"] = input.TaskId, ["bookId"] = input.BookId };
        if (input.PreviousTaskId.HasValue) body["previousTaskId"] = input.PreviousTaskId.Value;
        return SendAsync(studentId, HttpMethod.Post, "", body, ct);
    }

    [HttpPost("{taskId:guid}/next")]
    public Task<IActionResult> NextAsync(Guid studentId, Guid taskId, NextRequest input, CancellationToken ct) =>
        SendAsync(studentId, HttpMethod.Post, $"/{taskId:D}/next",
            input.ReviewQuestionId is Guid review ? new() { ["reviewQuestionId"] = review } : new(), ct);

    [HttpPost("{taskId:guid}/answers")]
    public Task<IActionResult> AnswerAsync(Guid studentId, Guid taskId, AnswerRequest input, CancellationToken ct)
    {
        if (input.QuestionId == Guid.Empty || input.OptionId == Guid.Empty ||
            (input.Unknown ? 1 : 0) + (input.Skip ? 1 : 0) + (input.OptionId.HasValue ? 1 : 0) != 1) return Invalid();
        var body = new JsonObject { ["questionId"] = input.QuestionId };
        if (input.Unknown) body["unknown"] = true;
        else if (input.Skip) body["skip"] = true;
        else body["optionId"] = input.OptionId;
        return SendAsync(studentId, HttpMethod.Post, $"/{taskId:D}/answers", body, ct);
    }

    [HttpPost("reviews/next")]
    public Task<IActionResult> NextReviewAsync(Guid studentId, CancellationToken ct) =>
        SendAsync(studentId, HttpMethod.Post, "/reviews/next", new(), ct);

    [HttpGet("candidates")]
    public Task<IActionResult> CandidatesAsync(Guid studentId, [FromQuery] int page = 1, CancellationToken ct = default) =>
        page is < 1 or > 1000000 ? Invalid() : SendAsync(studentId, HttpMethod.Get, $"/candidates?page={page}", null, ct);

    private async Task<IActionResult> SendAsync(Guid studentId, HttpMethod method, string suffix, JsonObject? body, CancellationToken ct)
    {
        var verified = await authorization.ValidateAsync(User, studentId.ToString("D"), ct);
        if (!Guid.TryParse(verified, out var canonical))
            return StudentVocabularyProxyService.ToResult(StudentVocabularyProxyService.Error(403, "VOCAB_FORBIDDEN", "无权访问该学生的筛查任务"));
        var result = await proxy.SendAsync(method, $"students/{canonical:D}/screening{suffix}", body, ct);
        if (result.Status == 200 && result.Body["data"]?["items"] is JsonArray candidates)
        {
            foreach (var candidate in candidates.OfType<JsonObject>())
            {
                if (candidate["review"] == null && candidate["outcome"]?.ToString() != "unknown")
                    candidate.Remove("meaning");
            }
        }
        if (result.Status == 200 && result.Body["data"] is JsonObject data && data["question"] is JsonObject q)
        {
            var options = q["options"] as JsonArray;
            data["question"] = new JsonObject
            {
                ["questionId"] = q["questionId"]?.DeepClone(), ["word"] = q["word"]?.DeepClone(),
                ["position"] = q["position"]?.DeepClone(), ["options"] = new JsonArray((options ?? []).OfType<JsonObject>()
                    .Select(o => (JsonNode?)new JsonObject { ["optionId"] = o["optionId"]?.DeepClone(), ["text"] = o["text"]?.DeepClone() }).ToArray())
            };
        }
        return StudentVocabularyProxyService.ToResult(result);
    }

    private static Task<IActionResult> Invalid() => Task.FromResult(StudentVocabularyProxyService.ToResult(
        StudentVocabularyProxyService.Error(400, "SCREENING_INVALID", "筛查参数无效")));
}
