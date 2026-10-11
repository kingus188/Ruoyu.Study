using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

/// <summary>Read-only error-prone snapshots; Student owns classification and coverage.</summary>
[ApiController]
[Authorize]
[Route("api/admin/vocabulary")]
public sealed class AdminVocabularyErrorProneController(
    TeacherVocabularyAuthorization authorization, VocabularyStatisticsProxyService statistics) : ControllerBase
{
    [HttpGet("students/{studentId}/error-prone")]
    public async Task<IActionResult> ErrorProneAsync(string studentId, CancellationToken ct)
    {
        if (!Guid.TryParse(studentId, out var student) || student == Guid.Empty) return Invalid();
        var denied = await authorization.VerifyAsync(User, student, ct);
        if (denied != null) return denied;
        if (!QueryInt("page", 1, out var page) || !QueryInt("size", 20, out var size)
            || page < 1 || size is < 1 or > 100 || ((long)page - 1) * size > int.MaxValue) return Invalid();
        return await statistics.ReadAsync($"students/{student}/error-prone?page={page.ToString(CultureInfo.InvariantCulture)}&size={size.ToString(CultureInfo.InvariantCulture)}",
            node => VocabularyStatisticsProjection.ErrorProne(node, student, page, size), ct);
    }
    private bool QueryInt(string key, int fallback, out int value)
    {
        value = fallback;
        var entries = Request.Query.Where(pair => pair.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).ToArray();
        return entries.Length == 0 || (entries.Sum(pair => pair.Value.Count) == 1
            && int.TryParse(entries[0].Value[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out value));
    }
    private static IActionResult Invalid() => VocabularyStatisticsProxyService.Error(400, "VOCAB_INVALID_REQUEST", "统计参数无效");
}
