using System.Security.Claims;
using Ruoyu.Study.MistakeReviewBff.Shared;
using TeacherWebApi.Database;

namespace TeacherWebApi.Subjects;

/// <summary>
/// Teacher Portal implementation of <see cref="ISubjectResolver"/>. Returns the
/// subjects assigned to the current teacher via <see cref="TeacherDbService.GetSubjectsByUserIdAsync"/>.
/// </summary>
public class TeacherSubjectResolver : ISubjectResolver
{
    private readonly TeacherDbService _teacherDb;

    public TeacherSubjectResolver(TeacherDbService teacherDb)
    {
        _teacherDb = teacherDb;
    }

    public Task<List<int>> GetSubjectIdsAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? user.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId)) return Task.FromResult(new List<int>());
        return _teacherDb.GetSubjectsByUserIdAsync(userId, ct);
    }
}
