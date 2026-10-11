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
        // Domain authorization is also enforced downstream against its current state.
        if (Text(plan["controller"]) == "Teacher")
        {
            if (end || body.ContainsKey("bookId") || body.ContainsKey("unitIds")
                || !body.ContainsKey("dailyNewWords")
                || plan["dailyNewWords"] is not JsonValue daily || !daily.TryGetValue<int>(out var current))
                return Forbidden();
            if (body["dailyNewWords"]!.GetValue<int>() <= current) return Forbidden();
        }
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(end ? HttpMethod.Post : HttpMethod.Put,
            $"plans/{id}" + (end ? "/end" : ""), body, ct));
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
            if (create && (!body.ContainsKey("bookId") || !body.ContainsKey("dailyNewWords"))) return null;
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

    private static string? Text(JsonNode? node) => node is JsonValue value
        && value.TryGetValue<string>(out var text) ? text : null;
    private static IActionResult Fail(int status, string code, string message)
        => StudentVocabularyProxyService.ToResult(StudentVocabularyProxyService.Error(status, code, message));
    private static IActionResult Forbidden() => Fail(403, "VOCAB_PLAN_FORBIDDEN", "无权访问或修改该学生的计划");
    private static IActionResult Invalid() => Fail(400, "VOCAB_INVALID_REQUEST", "请求参数无效");
    private static IActionResult Unavailable() => Fail(503, "VOCAB_UNAVAILABLE", "词汇服务暂时不可用，请重试");
}
