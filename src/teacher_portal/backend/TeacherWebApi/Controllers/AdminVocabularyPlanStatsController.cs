using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

/// <summary>Authorize every existing plan before requesting read-only Student statistics.</summary>
[ApiController]
[Authorize]
[Route("api/admin/vocabulary/plans/stats")]
public sealed class AdminVocabularyPlanStatsController(
    TeacherVocabularyAuthorization authorization, VocabularyStatisticsProxyService statistics) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> ReadAsync([FromBody] JsonElement body, CancellationToken ct)
    {
        var students = Request.Query.Where(p => p.Key.Equals("studentId", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (students.Sum(p => p.Value.Count) != 1 || !Guid.TryParse(students[0].Value[0], out var student) || student == Guid.Empty) return Invalid();
        var denied = await authorization.VerifyAsync(User, student, ct);
        if (denied != null) return denied;
        if (body.ValueKind != JsonValueKind.Object) return Invalid();
        var fields = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in body.EnumerateObject())
            if (!fields.TryAdd(property.Name, property.Value)) return Invalid();
        if (!fields.TryGetValue("planIds", out var ids) || ids.ValueKind != JsonValueKind.Array || ids.GetArrayLength() is < 1 or > 100) return Invalid();
        var ordered = new List<Guid>();
        var requested = new HashSet<Guid>();
        foreach (var element in ids.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.String || !Guid.TryParse(element.GetString(), out var id) || id == Guid.Empty) return Invalid();
            if (requested.Add(id)) ordered.Add(id);
        }
        var offset = 0;
        if (fields.TryGetValue("tzOffsetMinutes", out var zone) && (zone.ValueKind != JsonValueKind.Number || !zone.TryGetInt32(out offset))) return Invalid();
        if (offset is < -720 or > 840) return Invalid();
        var batch = await statistics.PostAsync("plans/batch-get", new { planIds = ordered }, node => VocabularyStatisticsProjection.BatchOwners(node, requested), ct);
        ct.ThrowIfCancellationRequested();
        if (batch is not OkObjectResult { Value: JsonObject envelope } || envelope["data"] is not JsonArray plans) return batch;
        var found = new HashSet<Guid>();
        foreach (var plan in plans)
        {
            if (Guid.Parse(plan!["studentId"]!.GetValue<string>()) != student)
                return VocabularyStatisticsProxyService.Error(403, "VOCAB_FORBIDDEN", "无权访问该学生的词汇统计");
            found.Add(Guid.Parse(plan["id"]!.GetValue<string>()));
        }
        return await statistics.PostAsync("plans/stats", new { planIds = ordered, tzOffsetMinutes = offset },
            node => VocabularyStatisticsProjection.PlanStats(node, requested, found, student), ct);
    }
    private static IActionResult Invalid() => VocabularyStatisticsProxyService.Error(400, "VOCAB_INVALID_REQUEST", "统计参数无效");
}
