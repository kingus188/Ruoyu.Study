using System.Security.Claims;
using AssistantWebApi.Database;
using Ruoyu.Study.MistakeReviewBff.Shared;

namespace AssistantWebApi.Subjects;

/// <summary>
/// 助教端 ISubjectResolver 实现：查询 assistant_subjects 表返回当前助教授权的科目列表。
/// 与教师端 TeacherSubjectResolver（查 teacher_subjects 表）实现模式一致。
/// </summary>
public class AssistantSubjectResolver : ISubjectResolver
{
    private readonly AssistantDbService _assistantDb;

    public AssistantSubjectResolver(AssistantDbService assistantDb)
    {
        _assistantDb = assistantDb;
    }

    public List<int> GetSubjectIds(ClaimsPrincipal user)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? user.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId)) return new List<int>();
        return _assistantDb.GetSubjectsByUserId(userId) ?? new List<int>();
    }
}
