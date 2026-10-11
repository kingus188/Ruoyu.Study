using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

/// <summary>Authorized read-only overview; Student owns all statistics.</summary>
[ApiController]
[Authorize]
[Route("api/admin/vocabulary")]
public sealed class AdminVocabularyOverviewController(
    TeacherVocabularyAuthorization authorization, VocabularyStatisticsProxyService statistics) : ControllerBase
{
    [HttpGet("students/{studentId}/overview")]
    public async Task<IActionResult> OverviewAsync(string studentId, CancellationToken ct)
    {
        if (!Guid.TryParse(studentId, out var student) || student == Guid.Empty) return Invalid();
        var denied = await authorization.VerifyAsync(User, student, ct);
        if (denied != null) return denied;
        var entries = Request.Query.Where(pair => pair.Key.Equals("tzOffsetMinutes", StringComparison.OrdinalIgnoreCase)).ToArray();
        var offset = 0;
        if (entries.Length > 0 && (entries.Sum(pair => pair.Value.Count) != 1
            || !int.TryParse(entries[0].Value[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out offset))) return Invalid();
        if (offset is < -720 or > 840) return Invalid();
        return await statistics.ReadAsync($"students/{student}/overview?tzOffsetMinutes={offset.ToString(CultureInfo.InvariantCulture)}",
            node => VocabularyStatisticsProjection.Overview(node, student, offset), ct);
    }
    private static IActionResult Invalid() => VocabularyStatisticsProxyService.Error(400, "VOCAB_INVALID_REQUEST", "统计参数无效");
}
