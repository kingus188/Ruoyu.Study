using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Services;
using WebApi.Services;

namespace WebApi.Controllers;

/// <summary>Student-account authorization and canonical plan mutation boundary.</summary>
[ApiController]
[Authorize]
[Route("api/vocabulary")]
public sealed class VocabularyPlanController(
    StudentAuthorizationService authorization, StudentVocabularyProxyService proxy) : ControllerBase
{
    [HttpGet("catalog/books")]
    public async Task<IActionResult> GetBooksAsync(CancellationToken ct)
        => await ReadAsync("catalog/books", QueryStudentId(), ct);

    [HttpGet("catalog/books/unit-practice")]
    public async Task<IActionResult> GetUnitPracticeBooksAsync(CancellationToken ct)
        => await ReadAsync("catalog/books/unit-practice", QueryStudentId(), ct);

    [HttpGet("catalog/books/{bookId}/units")]
    public async Task<IActionResult> GetUnitsAsync(string bookId, CancellationToken ct)
        => string.IsNullOrWhiteSpace(bookId) ? Invalid() :
            await ReadAsync($"catalog/books/{Uri.EscapeDataString(bookId)}/units", QueryStudentId(), ct);

    [HttpGet("students/{studentId}/plan")]
    public async Task<IActionResult> GetPlanAsync(string studentId, CancellationToken ct)
        => await ReadAsync(null, studentId, ct);

    [HttpPost("students/{studentId}/plans")]
    public async Task<IActionResult> CreateAsync(string studentId, CancellationToken ct)
    {
        var (verified, error) = await VerifyAsync(studentId, ct);
        if (error != null) return error;
        var body = await BodyAsync(true, false, ct);
        if (body == null) return Invalid();
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Post,
            $"students/{Uri.EscapeDataString(verified!)}/plans", body, ct));
    }

    [HttpPut("plans/{planId}")]
    public async Task<IActionResult> UpdateAsync(string planId, CancellationToken ct)
        => await MutateAsync(planId, false, ct);

    [HttpPost("plans/{planId}/end")]
    public async Task<IActionResult> EndAsync(string planId, CancellationToken ct)
        => await MutateAsync(planId, true, ct);

    private async Task<IActionResult> ReadAsync(string? path, string? studentId, CancellationToken ct)
    {
        var (verified, error) = await VerifyAsync(studentId, ct);
        if (error != null) return error;
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Get,
            path ?? $"students/{Uri.EscapeDataString(verified!)}/plan", null, ct));
    }

    private async Task<IActionResult> MutateAsync(string planId, bool end, CancellationToken ct)
    {
        var (verified, error) = await VerifyAsync(QueryStudentId(), ct);
        if (error != null) return error;
        if (!Guid.TryParse(planId, out var id) || id == Guid.Empty) return Invalid();
        var body = await BodyAsync(false, end, ct);
        if (body == null) return Invalid();
        var lookup = await proxy.SendAsync(HttpMethod.Post, "plans/batch-get",
            new JsonObject { ["planIds"] = new JsonArray(id.ToString()) }, ct);
        if (lookup.Status != 200) return StudentVocabularyProxyService.ToResult(lookup);
        if (lookup.Body["data"] is not JsonObject data || data["plans"] is not JsonArray plans)
            return Unavailable();
        if (plans.Count == 0) return Fail(404, "VOCAB_PLAN_NOT_FOUND", "计划不存在");
        if (plans.Count != 1 || plans[0] is not JsonObject plan
            || !Guid.TryParse(Text(plan["id"]), out var foundId) || foundId != id
            || !Guid.TryParse(Text(plan["studentId"]), out var owner)) return Unavailable();
        if (owner != Guid.Parse(verified!)) return Forbidden();
        if (end) return Fail(409, "VOCAB_ROUTINE_CONTINUOUS", "日常背单词持续进行，请调整学习设置");
        // Domain authorization is also enforced downstream against its current state. On a
        // teacher-controlled plan a student may only expand the book list or raise the daily
        // count, never end the plan (ADR-0019 continuous plans).
        if (Text(plan["controller"]) == "Teacher")
        {
            if (body.ContainsKey("bookId") || body.ContainsKey("unitIds")
                || (!body.ContainsKey("segments") && !body.ContainsKey("dailyNewWords"))
                || plan["dailyNewWords"] is not JsonValue daily || !daily.TryGetValue<int>(out var current))
                return Forbidden();
            if (body["segments"] is JsonArray next && !IsExpansion(PlanSegments(plan), next)) return Forbidden();
            if (body.ContainsKey("dailyNewWords") && (body.ContainsKey("segments")
                    ? body["dailyNewWords"]!.GetValue<int>() < current
                    : body["dailyNewWords"]!.GetValue<int>() <= current))
                return Forbidden();
        }
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Put,
            $"plans/{id}", body, ct));
    }

    private async Task<(string? StudentId, IActionResult? Error)> VerifyAsync(string? requested, CancellationToken ct)
    {
        if (HasRepeatedStudentQuery()) return (null, Invalid());
        if (string.IsNullOrWhiteSpace(requested)) return (null, Forbidden());
        if (!Guid.TryParse(requested, out var id) || id == Guid.Empty) return (null, Invalid());
        var verified = await authorization.ValidateAsync(User, requested, ct);
        if (verified == null) return (null, Forbidden());
        if (!Guid.TryParse(verified, out var canonical) || canonical == Guid.Empty) return (null, Forbidden());
        return (verified, null);
    }

    private bool HasRepeatedStudentQuery() => Request.Query
        .Where(pair => pair.Key.Equals("studentId", StringComparison.OrdinalIgnoreCase))
        .Sum(pair => pair.Value.Count) > 1;
    private string? QueryStudentId() => Request.Query.FirstOrDefault(pair =>
        pair.Key.Equals("studentId", StringComparison.OrdinalIgnoreCase)).Value.FirstOrDefault();

    private async Task<JsonObject?> BodyAsync(bool create, bool end, CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var raw = await reader.ReadToEndAsync(ct);
        if (end && string.IsNullOrWhiteSpace(raw)) raw = "{}";
        var fields = end ? Array.Empty<HomeworkJsonParser.FieldDefinition>() : new[]
        {
            new HomeworkJsonParser.FieldDefinition("bookId", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("unitIds", HomeworkJsonParser.FieldType.StringArray),
            new HomeworkJsonParser.FieldDefinition("dailyNewWords", HomeworkJsonParser.FieldType.Int),
            new HomeworkJsonParser.FieldDefinition("version", HomeworkJsonParser.FieldType.Int)
        };
        HomeworkJsonParser.ParseResult parsed;
        try { parsed = HomeworkJsonParser.Parse(raw, fields, false); }
        catch (ArgumentException) { return null; }
        if (!parsed.IsValid || parsed.Normalized == null) return null;
        var body = parsed.Normalized;
        if (!end)
        {
            var (segments, segmentsValid) = ReadSegments(raw);
            if (!segmentsValid || (segments != null && (body.ContainsKey("bookId") || body.ContainsKey("unitIds")))) return null;
            if (segments != null) body["segments"] = segments;
            if (create && ((!body.ContainsKey("bookId") && segments == null) || !body.ContainsKey("dailyNewWords"))) return null;
            if (!create && !body.ContainsKey("version")) return null;
            if (body.ContainsKey("bookId"))
            {
                var book = body["bookId"]!.GetValue<string>().Trim();
                if (book.Length == 0) return null;
                body["bookId"] = book;
            }
            if (body.ContainsKey("dailyNewWords") && body["dailyNewWords"]!.GetValue<int>() is < 1 or > 200) return null;
            if (body["unitIds"] is JsonArray units)
            {
                var values = units.Select(unit => unit!.GetValue<string>().Trim()).ToArray();
                if (values.Any(string.IsNullOrEmpty)) return null;
                body["unitIds"] = new JsonArray(values.Select(value => JsonValue.Create(value)).ToArray());
            }
            if (create) body.Remove("version");
        }
        body["actor"] = new JsonObject { ["type"] = "student" };
        return body;
    }

    /// <summary>
    /// Optional ordered book list: 1–20 objects with a non-empty bookId and unitIds as a string array or
    /// null (whole book). Unknown properties are dropped; any other shape makes the request invalid.
    /// </summary>
    private static (JsonArray? Segments, bool Valid) ReadSegments(string raw)
    {
        JsonObject? root;
        try { root = JsonNode.Parse(raw) as JsonObject; }
        catch (System.Text.Json.JsonException) { return (null, false); }
        var variants = root?.Where(pair => pair.Key.Equals("segments", StringComparison.OrdinalIgnoreCase)).ToList() ?? [];
        if (variants.Count == 0) return (null, true);
        if (variants.Count > 1 || variants[0].Value is not JsonArray items || items.Count is < 1 or > 20) return (null, false);
        var segments = new JsonArray();
        var books = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (item is not JsonObject segment) return (null, false);
            var keys = segment.Select(pair => pair.Key).ToList();
            if (keys.Count(key => key.Equals("bookId", StringComparison.OrdinalIgnoreCase)) != 1
                || keys.Count(key => key.Equals("unitIds", StringComparison.OrdinalIgnoreCase)) > 1) return (null, false);
            var book = Text(segment.First(pair => pair.Key.Equals("bookId", StringComparison.OrdinalIgnoreCase)).Value)?.Trim();
            if (string.IsNullOrEmpty(book) || !books.Add(book)) return (null, false);
            var unitNode = segment.FirstOrDefault(pair => pair.Key.Equals("unitIds", StringComparison.OrdinalIgnoreCase)).Value;
            JsonArray? units = null;
            if (unitNode is JsonArray unitArray)
            {
                var values = unitArray.Select(unit => Text(unit)?.Trim()).ToList();
                if (values.Any(string.IsNullOrEmpty)) return (null, false);
                if (values.Count > 0) units = new JsonArray(values.Select(value => (JsonNode?)JsonValue.Create(value)).ToArray());
            }
            else if (unitNode is not null) return (null, false);
            segments.Add(new JsonObject { ["bookId"] = book, ["unitIds"] = units });
        }
        return (segments, true);
    }

    /// <summary>Current ordered book list of a plan; responses without segments are one book.</summary>
    private static List<(string BookId, List<string>? UnitIds)> PlanSegments(JsonObject plan)
    {
        static List<string>? Units(JsonNode? node) => node is JsonArray array && array.Count > 0
            ? array.Select(unit => Text(unit) ?? string.Empty).ToList() : null;
        if (plan["segments"] is JsonArray segments)
            return segments.OfType<JsonObject>().Select(segment => (Text(segment["bookId"]) ?? string.Empty, Units(segment["unitIds"]))).ToList();
        return [(Text(plan["bookId"]) ?? string.Empty, Units(plan["unitIds"]))];
    }

    /// <summary>
    /// Each current book keeps its position and is only expanded (units appended at the end, or partial
    /// units changed to the whole book); new books are only appended.
    /// </summary>
    private static bool IsExpansion(List<(string BookId, List<string>? UnitIds)> current, JsonArray next)
    {
        if (next.Count < current.Count) return false;
        for (var index = 0; index < current.Count; index++)
        {
            if (next[index] is not JsonObject segment || Text(segment["bookId"]) != current[index].BookId) return false;
            if (segment["unitIds"] is not JsonArray units) continue;
            var previous = current[index].UnitIds;
            if (previous == null || units.Count < previous.Count) return false;
            if (!units.Take(previous.Count).Select(unit => Text(unit)).SequenceEqual(previous)) return false;
        }
        return true;
    }

    private static string? Text(JsonNode? node) => node is JsonValue value
        && value.TryGetValue<string>(out var text) ? text : null;
    private static IActionResult Fail(int status, string code, string message)
        => StudentVocabularyProxyService.ToResult(StudentVocabularyProxyService.Error(status, code, message));
    private static IActionResult Forbidden() => Fail(403, "VOCAB_PLAN_FORBIDDEN", "无权访问或修改该学生的计划");
    private static IActionResult Invalid() => Fail(400, "VOCAB_INVALID_REQUEST", "请求参数无效");
    private static IActionResult Unavailable() => Fail(503, "VOCAB_UNAVAILABLE", "词汇服务暂时不可用，请重试");
}
