using System.Globalization;
using System.Text;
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
    /// <summary>Smallest accepted UTC offset, in minutes (UTC-12).</summary>
    private const int MinTimeZoneOffsetMinutes = -720;

    /// <summary>Largest accepted UTC offset, in minutes (UTC+14).</summary>
    private const int MaxTimeZoneOffsetMinutes = 840;

    /// <summary>Smallest accepted answer duration, in milliseconds.</summary>
    private const int MinElapsedMilliseconds = 0;

    /// <summary>Largest accepted answer duration, in milliseconds (24 hours).</summary>
    private const int MaxElapsedMilliseconds = 86_400_000;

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
            new HomeworkJsonParser.FieldDefinition("letters", HomeworkJsonParser.FieldType.StringArray),
            new HomeworkJsonParser.FieldDefinition("elapsedMs", HomeworkJsonParser.FieldType.Int),
            new HomeworkJsonParser.FieldDefinition("localDate", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("tzOffsetMinutes", HomeworkJsonParser.FieldType.Int)
        }, ct);
        if (body == null || !body.ContainsKey("elapsedMs") || !body.ContainsKey("tzOffsetMinutes")
            || !ValidDate(Text(body["localDate"])) || body["tzOffsetMinutes"]!.GetValue<int>() is < MinTimeZoneOffsetMinutes or > MaxTimeZoneOffsetMinutes
            || body["elapsedMs"]!.GetValue<int>() is < MinElapsedMilliseconds or > MaxElapsedMilliseconds) return Invalid();
        var unknown = body["unknown"]?.GetValue<bool>() == true;
        if ((unknown ? 1 : 0) + (body.ContainsKey("optionId") ? 1 : 0) + (body.ContainsKey("letters") ? 1 : 0) != 1) return Invalid();
        if (body.ContainsKey("optionId") && (!Guid.TryParse(Text(body["optionId"]), out var option) || option == Guid.Empty)) return Invalid();
        if (body["letters"] is JsonArray letters && (letters.Count == 0 || letters.Any(letter => !SingleScalar(Text(letter), true)))) return Invalid();
        body["studentId"] = student;
        var response = await proxy.SendAsync(HttpMethod.Post, $"questions/{question}/answer", body, ct);
        if (response.Status != 200) return StudentVocabularyProxyService.ToResult(response);
        var safe = ProjectAnswer(response.Body["data"], question);
        return safe == null ? Unavailable()
            : StudentVocabularyProxyService.ToResult((200, new JsonObject { ["success"] = true, ["data"] = safe }));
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
            || offset is < MinTimeZoneOffsetMinutes or > MaxTimeZoneOffsetMinutes) return Invalid();
        JsonObject? body = null;
        if (next)
        {
            body = await ParseAsync(freeReview ? Array.Empty<HomeworkJsonParser.FieldDefinition>() : new[]
            {
                new HomeworkJsonParser.FieldDefinition("mode", HomeworkJsonParser.FieldType.String),
                new HomeworkJsonParser.FieldDefinition("extraBatchId", HomeworkJsonParser.FieldType.String)
            }, ct);
            var mode = Text(body?["mode"])?.Trim().ToLowerInvariant();
            if (body == null || !freeReview && mode is not ("new" or "review" or "extra" or "extra-review")) return Invalid();
            if (!freeReview)
            {
                body["mode"] = mode;
                if (body.ContainsKey("extraBatchId"))
                {
                    if (mode is not ("extra" or "extra-review") || !Guid.TryParse(Text(body["extraBatchId"]), out var batch) || batch == Guid.Empty) return Invalid();
                    body["extraBatchId"] = batch.ToString();
                }
            }
        }
        var response = await proxy.SendAsync(next ? HttpMethod.Post : HttpMethod.Get,
            $"students/{Uri.EscapeDataString(student!)}/{(freeReview ? next ? "reviews/next" : "reviews" : next ? "questions/next" : "today")}?localDate={date}&tzOffsetMinutes={offset}", body, ct);
        if (freeReview && !next && response.Status == 200)
        {
            if (response.Body["data"] is not JsonObject review
                || Text(review["studentId"]) is not string owner || !Guid.TryParse(owner, out var ownerId)
                || ownerId != Guid.Parse(student!)
                || !DateOnly.TryParseExact(Text(review["localDate"]), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var providerDay)
                || review["allDue"] is not JsonValue count || !count.TryGetValue<int>(out var due) || due < 0)
                return Unavailable();
            response.Body = new JsonObject { ["success"] = true, ["data"] = new JsonObject
                { ["studentId"] = student, ["localDate"] = providerDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ["allDue"] = due } };
        }
        if (next && response.Status == 200)
        {
            var safe = ProjectNext(response.Body["data"], freeReview, Text(body?["mode"]));
            if (safe == null) return Unavailable();
            response.Body = new JsonObject { ["success"] = true, ["data"] = safe };
        }

        return StudentVocabularyProxyService.ToResult(response);
    }

    private static JsonObject? ProjectAnswer(JsonNode? node, Guid question)
    {
        try
        {
            if (node is not JsonObject data
                || !Guid.TryParse(Text(data["questionId"]), out var answered) || answered != question
                || Text(data["result"]) is not ("Correct" or "Wrong" or "Unknown")
                || Text(data["rating"]) is not ("Again" or "Hard" or "Good" or "Easy")
                || !DateTimeOffset.TryParse(Text(data["dueAt"]), CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) return null;
            var fill = data.ContainsKey("correctWord");
            if (fill ? string.IsNullOrEmpty(Text(data["correctWord"])) || !data.ContainsKey("correctOptionId") || data["correctOptionId"] != null
                : !Guid.TryParse(Text(data["correctOptionId"]), out var correct) || correct == Guid.Empty) return null;
            var safe = new JsonObject();
            foreach (var key in new[] { "questionId", "result", "correctOptionId", "rating", "dueAt" }) safe[key] = data[key]?.DeepClone();
            if (fill) safe["correctWord"] = data["correctWord"]!.DeepClone();
            // An unusable optional snapshot must not turn a committed grade into a failed answer.
            if (ProjectBatch(data["extraBatch"]) is { } batch
                && batch["completed"]!.GetValue<int>() > 0
                && (batch["completedAt"] is not null) == (batch["completed"]!.GetValue<int>() == batch["required"]!.GetValue<int>()))
                safe["extraBatch"] = batch;
            return safe;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or JsonException) { return null; }
    }

    private static JsonObject? ProjectBatch(JsonNode? node)
    {
        if (node is not JsonObject batch || !Guid.TryParse(Text(batch["id"]), out var id) || id == Guid.Empty
            || batch["target"] is not JsonValue targetValue || !targetValue.TryGetValue<int>(out var target) || target < 1
            || batch["required"] is not JsonValue requiredValue || !requiredValue.TryGetValue<int>(out var required) || required < 0 || required > target
            || batch["completed"] is not JsonValue completedValue || !completedValue.TryGetValue<int>(out var completed) || completed < 0 || completed > required
            || !batch.ContainsKey("completedAt") || batch["completedAt"] != null && (completed != required
                || !DateTimeOffset.TryParse(Text(batch["completedAt"]), CultureInfo.InvariantCulture, DateTimeStyles.None, out _))) return null;
        return new JsonObject { ["id"] = id.ToString(), ["target"] = target, ["required"] = required,
            ["completed"] = completed, ["completedAt"] = batch["completedAt"]?.DeepClone() };
    }

    private static JsonObject? ProjectNext(JsonNode? node, bool freeReview, string? mode)
    {
        try
        {
            if (node is not JsonObject data) return null;
            JsonObject? safe;
            if (Text(data["status"]) == "question")
            {
                var question = ProjectQuestion(data["question"], freeReview || mode == "extra-review");
                safe = question == null ? null : new JsonObject { ["status"] = "question", ["question"] = question };
            }
            else safe = Text(data["status"]) == "done" && Text(data["reason"]) is string reason
                && (!freeReview || reason is "no-due-reviews" or "no-reviewable-due-cards")
                ? new JsonObject { ["status"] = "done", ["reason"] = reason } : null;
            if (mode == "extra-review" && data["extraBatch"] is null) return null;
            if (safe != null && mode is ("extra" or "extra-review") && data["extraBatch"] != null)
            {
                var batch = ProjectBatch(data["extraBatch"]);
                if (batch is null) return null;
                var completed = batch["completed"]!.GetValue<int>();
                var required = batch["required"]!.GetValue<int>();
                if (Text(data["reason"]) == "extra-batch-completed" && (completed != required || batch["completedAt"] is null)) return null;
                if (mode == "extra-review")
                {
                    var valid = Text(safe["status"]) == "question"
                        ? completed < required && batch["completedAt"] is null
                        : Text(safe["reason"]) switch
                        {
                            "no-reviewable-words" => required == 0 && batch["completedAt"] is not null,
                            "extra-batch-completed" => required > 0,
                            _ => false,
                        };
                    if (!valid) return null;
                }
                safe["extraBatch"] = batch;
            }
            return safe;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or JsonException) { return null; }
    }

    private static JsonObject? ProjectQuestion(JsonNode? node, bool freeReview)
    {
        try
        {
            if (node is not JsonObject question
                || new[] { "id", "kind", "direction", "prompt", "expiresAt" }.Any(key => Text(question[key]) == null)) return null;
            var direction = Text(question["direction"]);
            if (direction is not ("EnglishToChinese" or "ChineseToEnglish" or "FillLetters" or "PartOfSpeechChoice"
                or "FormChoice" or "RelationChoice" or "FormFill")) return null;
            var kind = Text(question["kind"]);
            var fill = direction is "FillLetters" or "FormFill";
            var options = question["options"] as JsonArray;
            if (fill)
            {
                if (question.ContainsKey("options") || question["pattern"] is not JsonArray pattern
                    || !pattern.Any(letter => letter == null)
                    || pattern.Any(letter => letter != null && !SingleScalar(Text(letter)))) return null;
            }
            else if (options == null || options.Count != 4 || options.Any(option => option is not JsonObject
                || string.IsNullOrEmpty(Text(option["optionId"])) || Text(option["text"]) == null)) return null;
            if (freeReview && (Text(question["kind"]) != "Review"
                || !Guid.TryParse(Text(question["id"]), out var questionId) || questionId == Guid.Empty
                || !DateTimeOffset.TryParse(Text(question["expiresAt"]), CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
                || !fill && (options!.Any(option => !Guid.TryParse(Text(option!["optionId"]), out var optionId) || optionId == Guid.Empty)
                || options!.Select(option => Guid.Parse(Text(option!["optionId"])!)).Distinct().Count() != 4))) return null;
            var safe = new JsonObject();
            foreach (var key in new[] { "id", "kind", "direction", "prompt", "expiresAt" }) safe[key] = question[key]?.DeepClone();
            if (direction == "PartOfSpeechChoice")
            {
                var anchor = Text(question["anchorWord"]);
                var partOfSpeech = Text(question["partOfSpeech"]);
                if (Text(question["kind"]) != "Review" || string.IsNullOrWhiteSpace(anchor)
                    || partOfSpeech is not ("noun" or "verb" or "adjective" or "adverb" or "pronoun"
                        or "preposition" or "conjunction" or "determiner" or "article" or "numeral" or "interjection"))
                    return null;
                safe["anchorWord"] = anchor;
                safe["partOfSpeech"] = partOfSpeech;
            }
            if (direction is "FormChoice" or "RelationChoice" or "FormFill")
            {
                if (kind != "Review") return null;
                if (direction is "RelationChoice" or "FormFill")
                {
                    var anchor = Text(question["anchorWord"]);
                    if (string.IsNullOrWhiteSpace(anchor)) return null;
                    safe["anchorWord"] = anchor;
                }
                if (direction is "FormChoice" or "FormFill")
                {
                    var type = Text(question["relationType"]);
                    if (!KnownRelationType(type)) return null;
                    safe["relationType"] = type;
                }
                if (direction == "RelationChoice")
                {
                    var texts = options!.Select(option => Text(option!["text"])).ToArray();
                    if (texts.Any(text => !KnownRelationType(text)) || texts.Distinct(StringComparer.Ordinal).Count() != 4) return null;
                }
            }
            if (direction == "EnglishToChinese" && (kind is "New" or "Extra") && question["familySource"] is JsonObject source)
            {
                var sourceWord = Text(source["word"]);
                var type = Text(source["relationType"]);
                var sourceDirection = Text(source["direction"]);
                if (string.IsNullOrWhiteSpace(sourceWord) || !KnownRelationType(type)
                    || sourceDirection is not ("incoming" or "outgoing")) return null;
                safe["familySource"] = new JsonObject { ["word"] = sourceWord, ["relationType"] = type, ["direction"] = sourceDirection };
            }
            if (fill) safe["pattern"] = question["pattern"]!.DeepClone();
            else safe["options"] = new JsonArray(options!.Select(option => (JsonNode)new JsonObject
            { ["optionId"] = option!["optionId"]?.DeepClone(), ["text"] = option["text"]?.DeepClone() }).ToArray());
            return safe;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or JsonException) { return null; }
    }

    private static bool KnownRelationType(string? type) => type is "derived_noun" or "derived_verb" or "derived_adjective"
        or "derived_adverb" or "past_tense" or "past_participle" or "ing_form" or "third_person_singular"
        or "plural" or "comparative" or "superlative";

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
        catch (Exception error) when (error is ArgumentException or JsonException or InvalidOperationException) { return null; }
    }
    private static bool ValidDate(string? date) => DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    private static bool SingleScalar(string? text, bool letter = false) => !string.IsNullOrEmpty(text)
        && Rune.TryGetRuneAt(text, 0, out var rune) && rune.Utf16SequenceLength == text.Length && (!letter || Rune.IsLetter(rune));
    private static string? Text(JsonNode? node)
    {
        try { return node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null; }
        catch (InvalidOperationException) { return null; }
    }
    private static IActionResult Fail(int status, string code, string message) => StudentVocabularyProxyService.ToResult(StudentVocabularyProxyService.Error(status, code, message));
    private static IActionResult Invalid() => Fail(400, "VOCAB_INVALID_REQUEST", "学习参数无效，请检查后重试");
    private static IActionResult Unavailable() => Fail(503, "VOCAB_UNAVAILABLE", "词汇服务暂时不可用，请重试");
}
