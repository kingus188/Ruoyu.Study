using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

/// <summary>Read-only word lists behind the roster's mastered and due-review counts; Student owns the rules.</summary>
[ApiController]
[Authorize]
[Route("api/admin/vocabulary")]
public sealed class AdminVocabularyWordsController(
    TeacherVocabularyAuthorization authorization, VocabularyStatisticsProxyService statistics) : ControllerBase
{
    private const int MaxQueryLength = 50;

    [HttpGet("students/{studentId}/words")]
    public async Task<IActionResult> WordsAsync(string studentId, CancellationToken ct)
    {
        if (!Guid.TryParse(studentId, out var student) || student == Guid.Empty) return Invalid();
        var denied = await authorization.VerifyAsync(User, student, ct);
        if (denied != null) return denied;
        if (!QueryText("view", out var view) || view is not ("mastered" or "due")) return Invalid();
        if (!QueryText("q", out var rawQuery)) return Invalid();
        var query = string.IsNullOrWhiteSpace(rawQuery) ? null : rawQuery.Trim();
        if (query is { Length: > MaxQueryLength }) return Invalid();
        if (!QueryInt("page", 1, out var page) || !QueryInt("size", 20, out var size)
            || page < 1 || size is < 1 or > 100 || ((long)page - 1) * size > int.MaxValue) return Invalid();
        var path = $"students/{student}/words?view={view}&page={page.ToString(CultureInfo.InvariantCulture)}&size={size.ToString(CultureInfo.InvariantCulture)}"
            + (query is null ? "" : "&q=" + Uri.EscapeDataString(query));
        return await statistics.ReadAsync(path, node => VocabularyStatisticsProjection.Words(node, student, view, query, page, size), ct);
    }

    // Absent is allowed (null); a repeated key, in any letter case, is rejected.
    private bool QueryText(string key, out string? value)
    {
        value = null;
        var entries = Request.Query.Where(pair => pair.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (entries.Length == 0) return true;
        if (entries.Sum(pair => pair.Value.Count) != 1) return false;
        value = entries[0].Value[0];
        return true;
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
