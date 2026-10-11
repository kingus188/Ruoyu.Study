using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeReviewBff.Shared;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Database;

namespace TeacherWebApi.Services;

/// <summary>Fail-closed, read-only teacher statistics authorization boundary.</summary>
public sealed class TeacherVocabularyAuthorization(
    TeacherDbService teachers, ISubjectResolver subjects, IStudentInfoFetcher students)
{
    public async Task<IActionResult?> VerifyAsync(ClaimsPrincipal user, Guid student, CancellationToken ct)
    {
        var claim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("sub")?.Value;
        if (!Guid.TryParse(claim, out var teacher) || teacher == Guid.Empty) return Forbidden();
        try
        {
            ct.ThrowIfCancellationRequested();
            if (!teachers.IsTeacherByUserId(teacher.ToString()) || !subjects.GetSubjectIds(user).Contains(3))
                return Forbidden();
            var managed = await students.FetchAsync(teacher.ToString(), ct);
            ct.ThrowIfCancellationRequested();
            if (managed is null || !managed.Any(s => Guid.TryParse(s.Id, out var id) && id == student)) return Forbidden();
            return null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { return VocabularyStatisticsProxyService.Unavailable(); }
    }

    private static IActionResult Forbidden() => VocabularyStatisticsProxyService.Error(403, "VOCAB_FORBIDDEN", "无权访问该学生的词汇统计");
}
