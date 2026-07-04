using System.Security.Claims;
using Ruoyu.Study.MistakeReviewBff.Shared;
using TeacherWebApi.Database;

namespace TeacherWebApi.Subjects;

/// <summary>
/// Teacher Portal implementation of <see cref="ISubjectResolver"/>. Returns the
/// subjects assigned to the current teacher via <see cref="TeacherDbService.GetSubjectsByUserId"/>.
/// </summary>
public class TeacherSubjectResolver : ISubjectResolver
{
    private readonly TeacherDbService _teacherDb;

    public TeacherSubjectResolver(TeacherDbService teacherDb)
    {
        _teacherDb = teacherDb;
    }

    public List<int> GetSubjectIds(ClaimsPrincipal user)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? user.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId)) return new List<int>();
        return _teacherDb.GetSubjectsByUserId(userId) ?? new List<int>();
    }
}
