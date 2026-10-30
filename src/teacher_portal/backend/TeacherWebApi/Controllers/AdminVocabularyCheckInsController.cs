using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

/// <summary>Read-only check-in calendar of one managed student; Student owns the day states and streak.</summary>
[ApiController]
[Authorize]
[Route("api/admin/vocabulary")]
public sealed class AdminVocabularyCheckInsController(
    TeacherVocabularyAuthorization authorization, VocabularyStatisticsProxyService statistics) : ControllerBase
{
    [HttpGet("students/{studentId}/check-ins")]
    public async Task<IActionResult> CheckInsAsync(string studentId, CancellationToken ct)
    {
        if (!Guid.TryParse(studentId, out var student) || student == Guid.Empty) return Invalid();
        var denied = await authorization.VerifyAsync(User, student, ct);
        if (denied != null) return denied;
        if (!QueryDate("from", out var from) || !QueryDate("to", out var to)
            || to < from || to.DayNumber - from.DayNumber + 1 > 62) return Invalid();
        return await statistics.ReadAsync($"students/{student}/check-ins?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&tzOffsetMinutes=480",
            node => VocabularyStatisticsProjection.CheckIns(node, student, from, to), ct);
    }
    private bool QueryDate(string key, out DateOnly value)
    {
        value = default;
        var entries = Request.Query.Where(pair => pair.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).ToArray();
        return entries.Length == 1 && entries[0].Value.Count == 1
            && DateOnly.TryParseExact(entries[0].Value[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }
    private static IActionResult Invalid() => VocabularyStatisticsProxyService.Error(400, "VOCAB_INVALID_REQUEST", "统计参数无效");
}
