using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Services;
using WebApi.Services;

namespace WebApi.Controllers;

/// <summary>Authorized, read-only projections of Student statistics.</summary>
[ApiController]
[Authorize]
[Route("api/vocabulary")]
public sealed class VocabularyStatsController(
    StudentAuthorizationService authorization, StudentVocabularyProxyService proxy) : ControllerBase
{
    [HttpGet("students/{studentId}/overview")]
    public async Task<IActionResult> OverviewAsync(string studentId, CancellationToken ct)
    {
        var (id, error) = await VerifyAsync(studentId, ct);
        if (error != null) return error;
        if (!QueryInt("tzOffsetMinutes", 0, out var offset) || offset is < -720 or > 840) return Invalid();
        var response = await proxy.SendAsync(HttpMethod.Get,
            $"students/{id}/overview?tzOffsetMinutes={offset.ToString(CultureInfo.InvariantCulture)}", null, ct);
        return Project(response, node => VocabularyStatsProjection.Overview(node, id));
    }

    [HttpGet("students/{studentId}/error-prone")]
    public async Task<IActionResult> ErrorProneAsync(string studentId, CancellationToken ct)
    {
        var (id, error) = await VerifyAsync(studentId, ct);
        if (error != null) return error;
        if (!QueryInt("page", 1, out var page) || !QueryInt("size", 20, out var size)
            || page < 1 || size is < 1 or > 100 || ((long)page - 1) * size > int.MaxValue) return Invalid();
        var response = await proxy.SendAsync(HttpMethod.Get,
            $"students/{id}/error-prone?page={page.ToString(CultureInfo.InvariantCulture)}&size={size.ToString(CultureInfo.InvariantCulture)}", null, ct);
        return Project(response, node => VocabularyStatsProjection.ErrorProne(node, id, page, size));
    }

    /// <summary>Read-only check-in calendar: day states for one local-date range plus cumulative days and the streak.</summary>
    [HttpGet("students/{studentId}/check-ins")]
    public async Task<IActionResult> CheckInsAsync(string studentId, CancellationToken ct)
    {
        var (id, error) = await VerifyAsync(studentId, ct);
        if (error != null) return error;
        if (!QueryInt("tzOffsetMinutes", 0, out var offset) || offset is < -720 or > 840
            || !QueryDate("from", out var from) || !QueryDate("to", out var to)
            || to < from || to.DayNumber - from.DayNumber + 1 > 62) return Invalid();
        var response = await proxy.SendAsync(HttpMethod.Get,
            $"students/{id}/check-ins?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&tzOffsetMinutes={offset.ToString(CultureInfo.InvariantCulture)}", null, ct);
        return Project(response, node => VocabularyStatsProjection.CheckIns(node, id, from, to));
    }

    [HttpPost("plans/stats")]
    public async Task<IActionResult> PlansAsync(CancellationToken ct)
    {
        var (student, error) = await VerifyAsync(QueryValue("studentId"), ct);
        if (error != null) return error;
        JsonObject? body;
        try
        {
            using var reader = new StreamReader(Request.Body);
            var parsed = HomeworkJsonParser.Parse(await reader.ReadToEndAsync(ct),
                [new("planIds", HomeworkJsonParser.FieldType.StringArray),
                 new("tzOffsetMinutes", HomeworkJsonParser.FieldType.Int)], false);
            body = parsed.IsValid ? parsed.Normalized : null;
        }
        catch (ArgumentException) { return Invalid(); }
        if (body?["planIds"] is not JsonArray values || values.Count is < 1 or > 100) return Invalid();
        var ids = new List<Guid>();
        foreach (var value in values)
        {
            if (!Guid.TryParse(value?.GetValue<string>(), out var id) || id == Guid.Empty) return Invalid();
            if (!ids.Contains(id)) ids.Add(id);
        }
        var offset = body["tzOffsetMinutes"]?.GetValue<int>() ?? 0;
        if (offset is < -720 or > 840) return Invalid();
        var canonical = new JsonObject { ["planIds"] = new JsonArray(ids.Select(id => JsonValue.Create(id.ToString())).ToArray()) };
        var lookup = await proxy.SendAsync(HttpMethod.Post, "plans/batch-get", canonical, ct);
        if (lookup.Status != 200) return StudentVocabularyProxyService.ToResult(lookup);
        var found = new HashSet<Guid>();
        try
        {
            if (lookup.Body["data"] is not JsonObject data || data["plans"] is not JsonArray plans) return Unavailable();
            var owners = new List<Guid>();
            foreach (var plan in plans)
            {
                if (plan is not JsonObject item || !VocabularyStatsProjection.TryId(item["id"], out var id)
                    || !ids.Contains(id) || !found.Add(id)
                    || !VocabularyStatsProjection.TryId(item["studentId"], out var owner)) return Unavailable();
                owners.Add(owner);
            }
            if (owners.Any(owner => owner != student)) return Forbidden();
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException) { return Unavailable(); }
        canonical["tzOffsetMinutes"] = offset;
        var response = await proxy.SendAsync(HttpMethod.Post, "plans/stats", canonical, ct);
        return Project(response, node => VocabularyStatsProjection.Plans(node, student, ids, found));
    }

    private async Task<(Guid Id, IActionResult? Error)> VerifyAsync(string? value, CancellationToken ct)
    {
        if (Request.Query.Where(pair => pair.Key.Equals("studentId", StringComparison.OrdinalIgnoreCase)).Sum(pair => pair.Value.Count) > 1)
            return (Guid.Empty, Invalid());
        if (string.IsNullOrWhiteSpace(value)) return (Guid.Empty, Forbidden());
        if (!Guid.TryParse(value, out var id) || id == Guid.Empty) return (Guid.Empty, Invalid());
        var verified = await authorization.ValidateAsync(User, id.ToString(), ct);
        if (!Guid.TryParse(verified, out var canonical) || canonical != id) return (Guid.Empty, Forbidden());
        return (canonical, null);
    }
    private string? QueryValue(string key) => Request.Query.FirstOrDefault(pair => pair.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Value.FirstOrDefault();
    private bool QueryInt(string key, int defaultValue, out int value)
    {
        value = defaultValue;
        var entries = Request.Query.Where(pair => pair.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).ToArray();
        return entries.Length == 0 || (entries.Sum(pair => pair.Value.Count) == 1
            && int.TryParse(entries[0].Value[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out value));
    }
    private bool QueryDate(string key, out DateOnly value)
    {
        value = default;
        var entries = Request.Query.Where(pair => pair.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).ToArray();
        return entries.Length == 1 && entries[0].Value.Count == 1
            && DateOnly.TryParseExact(entries[0].Value[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }
    private static IActionResult Project((int Status, JsonObject Body) response, Func<JsonNode?, JsonNode> projection)
    {
        if (response.Status != 200) return StudentVocabularyProxyService.ToResult(response);
        try { return new OkObjectResult(new JsonObject { ["success"] = true, ["data"] = projection(response.Body["data"]) }); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or FormatException) { return Unavailable(); }
    }
    private static IActionResult Invalid() => StudentVocabularyProxyService.ToResult(StudentVocabularyProxyService.Error(400, "VOCAB_INVALID_REQUEST", "统计参数无效"));
    private static IActionResult Forbidden() => StudentVocabularyProxyService.ToResult(StudentVocabularyProxyService.Error(403, "VOCAB_PLAN_FORBIDDEN", "无权访问该学生的统计"));
    private static IActionResult Unavailable() => StudentVocabularyProxyService.ToResult(StudentVocabularyProxyService.Error(503, "VOCAB_UNAVAILABLE", "词汇统计暂时不可用，请重试"));
}
