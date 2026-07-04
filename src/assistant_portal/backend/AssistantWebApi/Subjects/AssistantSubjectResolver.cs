using System.Security.Claims;
using Ruoyu.Study.MistakeReviewBff.Shared;

namespace AssistantWebApi.Subjects;

/// <summary>
/// 助教端 ISubjectResolver 实现：助教不绑定学科，返回全部科目 [1..9]。
/// 与教师端 TeacherSubjectResolver（查 teacher_subjects 表）形成对比。
/// </summary>
public class AssistantSubjectResolver : ISubjectResolver
{
    public List<int> GetSubjectIds(ClaimsPrincipal user)
    {
        return Enumerable.Range(1, 9).ToList();
    }
}
