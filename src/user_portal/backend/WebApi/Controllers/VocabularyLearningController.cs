using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Services;
using WebApi.Services;

namespace WebApi.Controllers;

/// <summary>Authorized daily learning boundary with canonical requests and answer-free questions.</summary>
[ApiController]
[Authorize]
[Route("api/vocabulary")]
public sealed class VocabularyLearningController(
    StudentAuthorizationService authorization, StudentVocabularyProxyService proxy) : ControllerBase
{
    [HttpGet("students/{studentId}/today")]
    public async Task<IActionResult> TodayAsync(string studentId, CancellationToken ct)
        => await DailyAsync(studentId, false, ct);

    [HttpPost("students/{studentId}/questions/next")]
    public async Task<IActionResult> NextAsync(string studentId, CancellationToken ct)
        => await DailyAsync(studentId, true, ct);

    [HttpGet("students/{studentId}/reviews")]
    public async Task<IActionResult> ReviewsAsync(string studentId, CancellationToken ct)
        => await DailyAsync(studentId, false, ct, true);

    [HttpPost("students/{studentId}/reviews/next")]
    public async Task<IActionResult> ReviewNextAsync(string studentId, CancellationToken ct)
        => await DailyAsync(studentId, true, ct, true);

    [HttpPost("questions/{questionId}/answer")]
    public async Task<IActionResult> AnswerAsync(string questionId, CancellationToken ct)
    {
        var (student, error) = await VerifyAsync(Query("studentId"), ct);
        if (error != null) return error;
        if (!Guid.TryParse(questionId, out var question) || question == Guid.Empty) return Invalid();
        var body = await ParseAsync(new[]
        {
            new HomeworkJsonParser.FieldDefinition("optionId", HomeworkJsonParser.FieldType.String),
            
            new HomeworkJsonParser.FieldDefinition("elapsedMs", HomeworkJsonParser.FieldType.Int),
            new HomeworkJsonParser.FieldDefinition("localDate", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("tzOffsetMinutes", HomeworkJsonParser.FieldType.Int)
        }, ct);
        if (body == null || !body.ContainsKey("elapsedMs") || !body.ContainsKey("tzOffsetMinutes")
            || !ValidDate(Text(body["localDate"])) || body["tzOffsetMinutes"]!.GetValue<int>() is < -720 or > 840
            || body["elapsedMs"]!.GetValue<int>() is < 0 or > 86400000) return Invalid();
        var unknown = body["unknown"]?.GetValue<bool>() == true;
        if (unknown == body.ContainsKey("optionId")) return Invalid();
        if (!unknown && (!Guid.TryParse(Text(body["optionId"]), out var option) || option == Guid.Empty)) return Invalid();
        body["studentId"] = student;
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Post,
            $"questions/{question}/answer", body, ct));
    }

    [HttpGet("questions/{questionId}/audio")]
    public async Task<IActionResult> AudioAsync(string questionId, CancellationToken ct)
    {
        var (student, error) = await VerifyAsync(Query("studentId"), ct);
        if (error != null) return error;
        if (!Guid.TryParse(questionId, out var question) || question == Guid.Empty
            || !Single("locale") || Query("locale") is not ("en-GB" or "en-US")) return Invalid();
        var locale = Query("locale")!;
        var response = await proxy.SendAsync(HttpMethod.Get,
            $"questions/{question}/audio?studentId={Uri.EscapeDataString(student!)}&locale={locale}", null, ct);
        if (response.Status != 200) return StudentVocabularyProxyService.ToResult(response);
        if (response.Body["data"] is not JsonObject data || Text(data["locale"]) != locale
            || Text(data["status"]) is not ("missing" or "ready" or "stale")
            || !data.ContainsKey("url") || !data.ContainsKey("expiresAt")) return Unavailable();
        if (Text(data["status"]) == "missing")
        {
            if (data["url"] != null || data["expiresAt"] != null) return Unavailable();
        }
        else if (!Uri.TryCreate(Text(data["url"]), UriKind.Absolute, out var url)
            || url.Scheme is not ("http" or "https")
            || !DateTimeOffset.TryParse(Text(data["expiresAt"]), CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            return Unavailable();
        var safe = new JsonObject();
        foreach (var key in new[] { "locale", "status", "url", "expiresAt" }) safe[key] = data[key]?.DeepClone();
        return StudentVocabularyProxyService.ToResult((200, new JsonObject { ["success"] = true, ["data"] = safe }));
    }

    private async Task<IActionResult> DailyAsync(string studentId, bool next, CancellationToken ct, bool freeReview = false)
    {
        var (student, error) = await VerifyAsync(studentId, ct);
        if (error != null) return error;
        var date = Query("localDate");
        if (!Single("localDate") || !Single("tzOffsetMinutes") || !ValidDate(date)
            || !int.TryParse(Query("tzOffsetMinutes"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var offset)
            || offset is < -720 or > 840) return Invalid();
        JsonObject? body = null;
        if (next)
        {
            body = await ParseAsync(freeReview ? Array.Empty<HomeworkJsonParser.FieldDefinition>() : new[] { new HomeworkJsonParser.FieldDefinition("mode", HomeworkJsonParser.FieldType.String) }, ct);
            var mode = Text(body?["mode"])?.Trim().ToLowerInvariant();
            if (body == null || !freeReview && mode is not ("new" or "review" or "extra")) return Invalid();
            if (!freeReview) body["mode"] = mode;
        }
        var response = await proxy.SendAsync(next ? HttpMethod.Post : HttpMethod.Get,
            $"students/{Uri.EscapeDataString(student!)}/{(freeReview ? next ? "reviews/next" : "reviews" : next ? "questions/next" : "today")}?localDate={date}&tzOffsetMinutes={offset}", body, ct);
        if (freeReview && !next && response.Status == 200)
        {
            if (response.Body["data"] is not JsonObject review
                || Text(review["studentId"]) is not string owner || !Guid.TryParse(owner, out var ownerId)
                || ownerId != Guid.Parse(student!) || Text(review["localDate"]) != date
                || review["allDue"] is not JsonValue count || !count.TryGetValue<int>(out var due) || due < 0)
                return Unavailable();
            response.Body = new JsonObject { ["success"] = true, ["data"] = new JsonObject
                { ["studentId"] = student, ["localDate"] = date, ["allDue"] = due } };
        }
        if (next && response.Status == 200)
        {
            // Only public question fields can cross the browser boundary, even if an upstream adds metadata.
            if (response.Body["data"] is not JsonObject data) return Unavailable();
            if (Text(data["status"]) == "question")
            {
                if (data["question"] is not JsonObject question || question["options"] is not JsonArray options
                    || options.Count != 4 || options.Any(option => option is not JsonObject
                        || string.IsNullOrEmpty(Text(option["optionId"])) || Text(option["text"]) == null)
                    || new[] { "id", "kind", "direction", "prompt", "expiresAt" }.Any(key => Text(question[key]) == null)) return Unavailable();
                if (freeReview && (Text(question["kind"]) != "Review"
                    || Text(question["direction"]) is not ("EnglishToChinese" or "ChineseToEnglish")
                    || !Guid.TryParse(Text(question["id"]), out var questionId) || questionId == Guid.Empty
                    || !DateTimeOffset.TryParse(Text(question["expiresAt"]), CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
                    || options.Any(option => !Guid.TryParse(Text(option!["optionId"]), out var optionId) || optionId == Guid.Empty)
                    || options.Select(option => Guid.Parse(Text(option!["optionId"])!)).Distinct().Count() != 4)) return Unavailable();
                var safe = new JsonObject();
                foreach (var key in new[] { "id", "kind", "direction", "prompt", "expiresAt" }) safe[key] = question[key]?.DeepClone();
                safe["options"] = new JsonArray(options.Select(option => (JsonNode)new JsonObject
                { ["optionId"] = option!["optionId"]?.DeepClone(), ["text"] = option["text"]?.DeepClone() }).ToArray());
                response.Body["data"] = new JsonObject { ["status"] = "question", ["question"] = safe };
            }
            else if (Text(data["status"]) == "done" && Text(data["reason"]) is string reason
                && (!freeReview || reason is "no-due-reviews" or "no-reviewable-due-cards"))
                response.Body["data"] = new JsonObject { ["status"] = "done", ["reason"] = reason };
            else return Unavailable();
            response.Body = new JsonObject { ["success"] = true, ["data"] = response.Body["data"]?.DeepClone() };
        }
        return StudentVocabularyProxyService.ToResult(response);
    }

    private async Task<(string? Student, IActionResult? Error)> VerifyAsync(string? requested, CancellationToken ct)
    {
        if (!Single("studentId", false)) return (null, Invalid());
        if (string.IsNullOrWhiteSpace(requested)) return (null, Fail(403, "VOCAB_FORBIDDEN", "请选择关联学生"));
        if (!Guid.TryParse(requested, out var id) || id == Guid.Empty) return (null, Invalid());
        var student = await authorization.ValidateAsync(User, requested, ct);
        return student == null ? (null, Fail(403, "VOCAB_FORBIDDEN", "无权访问该学生的学习记录")) : (student, null);
    }
    private string? Query(string key) => Request.Query.FirstOrDefault(pair => pair.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Value.FirstOrDefault();
    private bool Single(string key, bool required = true)
    {
        var count = Request.Query.Where(pair => pair.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Sum(pair => pair.Value.Count);
        return required ? count == 1 : count <= 1;
    }
    private async Task<JsonObject?> ParseAsync(HomeworkJsonParser.FieldDefinition[] fields, CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        try
        {
            using var document = JsonDocument.Parse(await reader.ReadToEndAsync(ct));
            if (document.RootElement.ValueKind != JsonValueKind.Object) return null;
            var raw = new JsonObject();
            bool? unknown = null;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (fields.Any(field => field.CanonicalName == "optionId") && property.Name.Equals("unknown", StringComparison.OrdinalIgnoreCase))
                {
                    if (property.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return null;
                    var value = property.Value.GetBoolean();
                    if (unknown.HasValue && unknown.Value != value) return null;
                    unknown = value;
                    continue;
                }
                var field = fields.FirstOrDefault(field => field.CanonicalName.Equals(property.Name, StringComparison.OrdinalIgnoreCase));
                if (field == null) continue;
                var node = JsonNode.Parse(property.Value.GetRawText());
                if (raw.ContainsKey(field.CanonicalName) && !JsonNode.DeepEquals(raw[field.CanonicalName], node)) return null;
                raw[field.CanonicalName] = node;
            }
            var parsed = HomeworkJsonParser.ParseRaw(raw, fields, false);
            if (!parsed.IsValid || parsed.Normalized == null) return null;
            if (unknown.HasValue && fields.Any(field => field.CanonicalName == "optionId")) parsed.Normalized["unknown"] = unknown.Value;
            return parsed.Normalized;
        }
        catch (Exception error) when (error is ArgumentException or JsonException) { return null; }
    }
    private static bool ValidDate(string? date) => DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
    private static IActionResult Fail(int status, string code, string message) => StudentVocabularyProxyService.ToResult(StudentVocabularyProxyService.Error(status, code, message));
    private static IActionResult Invalid() => Fail(400, "VOCAB_INVALID_REQUEST", "学习参数无效，请检查后重试");
    private static IActionResult Unavailable() => Fail(503, "VOCAB_UNAVAILABLE", "词汇服务暂时不可用，请重试");
}
