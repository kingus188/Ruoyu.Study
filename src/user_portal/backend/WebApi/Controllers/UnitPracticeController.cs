using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/vocabulary/students/{studentId:guid}/unit-practice")]
public sealed class UnitPracticeController(StudentAuthorizationService authorization, StudentVocabularyProxyService proxy) : ControllerBase
{
    public sealed record StartRequest(Guid SessionId, string? BookId, string? UnitId, Guid? PreviousSessionId, string? Mode = null);
    public sealed record AnswerRequest(Guid QuestionId, string? Answer, Guid? OptionId = null, List<string>? Letters = null, bool Unknown = false);

    private static readonly string[] Modes = ["spelling", "choice", "mixed"];
    // Fields each question type may show; correct flags and answer words never leave the BFF.
    private static readonly string[] QuestionFields =
        ["questionId", "position", "type", "meaning", "partOfSpeech", "spellingHint", "prompt", "pattern", "anchorWord"];

    [HttpGet]
    public Task<IActionResult> CurrentAsync(Guid studentId, CancellationToken ct) =>
        ForwardAsync(studentId, HttpMethod.Get, "", null, ct);

    [HttpPost, RequestSizeLimit(65536)]
    public Task<IActionResult> StartAsync(Guid studentId, StartRequest request, CancellationToken ct)
    {
        if (request.SessionId == Guid.Empty || request.PreviousSessionId == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.BookId) || string.IsNullOrWhiteSpace(request.UnitId) ||
            (request.Mode != null && !Modes.Contains(request.Mode)))
            return Task.FromResult(Invalid());

        var body = new JsonObject { ["sessionId"] = request.SessionId, ["bookId"] = request.BookId, ["unitId"] = request.UnitId };
        if (request.PreviousSessionId is Guid previous) body["previousSessionId"] = previous;
        if (request.Mode != null) body["mode"] = request.Mode;
        return ForwardAsync(studentId, HttpMethod.Post, "", body, ct);
    }

    [HttpPost("{sessionId:guid}/answers"), RequestSizeLimit(65536)]
    public Task<IActionResult> AnswerAsync(Guid studentId, Guid sessionId, AnswerRequest request, CancellationToken ct)
    {
        var given = (request.Answer != null ? 1 : 0) + (request.OptionId != null ? 1 : 0) + (request.Letters != null ? 1 : 0) + (request.Unknown ? 1 : 0);
        if (sessionId == Guid.Empty || request.QuestionId == Guid.Empty || given != 1 ||
            (request.Answer != null && string.IsNullOrWhiteSpace(request.Answer)) || request.OptionId == Guid.Empty ||
            request.Letters is { Count: 0 } || request.Letters?.Any(string.IsNullOrEmpty) == true)
            return Task.FromResult(Invalid());
        var body = new JsonObject { ["questionId"] = request.QuestionId };
        if (request.Unknown) body["unknown"] = true;
        else if (request.OptionId is Guid option) body["optionId"] = option;
        else if (request.Letters != null) body["letters"] = new JsonArray(request.Letters.Select(letter => (JsonNode?)letter).ToArray());
        else body["answer"] = request.Answer;
        return ForwardAsync(studentId, HttpMethod.Post, $"/{sessionId:D}/answers", body, ct);
    }

    [HttpPut("{sessionId:guid}/rounds/{round:int}")]
    public Task<IActionResult> RetryAsync(Guid studentId, Guid sessionId, int round, CancellationToken ct) =>
        sessionId == Guid.Empty || round < 2 ? Task.FromResult(Invalid()) :
            ForwardAsync(studentId, HttpMethod.Put, $"/{sessionId:D}/rounds/{round}", null, ct);

    private async Task<IActionResult> ForwardAsync(Guid studentId, HttpMethod method, string suffix, JsonObject? body, CancellationToken ct)
    {
        var verified = await authorization.ValidateAsync(User, studentId.ToString("D"), ct);
        if (!Guid.TryParse(verified, out var canonical))
            return StudentVocabularyProxyService.ToResult(StudentVocabularyProxyService.Error(403, "VOCAB_FORBIDDEN", "无权访问该学生的练习"));
        var response = await proxy.SendAsync(method, $"students/{canonical:D}/unit-practice{suffix}", body, ct);
        if (response.Status == 200 && response.Body["data"] is JsonObject data && data["nextQuestion"] is JsonObject question)
        {
            var prompt = new JsonObject();
            foreach (var name in QuestionFields)
                if (question.ContainsKey(name)) prompt[name] = question[name]?.DeepClone();
            if (question["options"] is JsonArray options)
                prompt["options"] = new JsonArray(options.OfType<JsonObject>().Select(option =>
                    (JsonNode?)new JsonObject { ["optionId"] = option["optionId"]?.DeepClone(), ["text"] = option["text"]?.DeepClone() }).ToArray());
            data["nextQuestion"] = prompt;
        }
        return StudentVocabularyProxyService.ToResult(response);
    }

    private static IActionResult Invalid() => StudentVocabularyProxyService.ToResult(
        StudentVocabularyProxyService.Error(400, "VOCAB_PRACTICE_INVALID", "练习参数无效"));
}
