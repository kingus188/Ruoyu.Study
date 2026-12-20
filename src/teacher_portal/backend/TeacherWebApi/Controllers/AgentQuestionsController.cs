using Ruoyu.Study.Common.Constants;
using Ruoyu.Study.PortalAuthBff.Shared.OpenAgent;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Database;

namespace TeacherWebApi.Controllers;

public sealed class AgentQuestionsController(AgentGateway gateway, TeacherDbService teachers,
    IStudentInfoFetcher students) : AgentQuestionsControllerBase(gateway)
{
    protected override int[] AssignedSubjects() => teachers.GetSubjectsByUserId(Account)
        .Where(SubjectConstants.DisplayNames.ContainsKey).Distinct().ToArray();

    protected override Task<bool> EligibleAsync(string account, CancellationToken ct)
        => Task.FromResult(teachers.IsTeacherByUserId(account) && teachers.GetSubjectsByUserId(account).Count > 0);

    protected override async Task<AgentSelection?> ResolveAsync(string studentId, int? subject, CancellationToken ct)
    {
        if (subject is not int assigned || !SubjectConstants.DisplayNames.ContainsKey(assigned)
            || !teachers.IsTeacherByUserId(Account) || !teachers.GetSubjectsByUserId(Account).Contains(assigned))
            return null;
        var student = (await students.FetchAsync(Account, ct)).FirstOrDefault(s =>
            !string.IsNullOrWhiteSpace(s.Id) && s.Id.Equals(studentId, StringComparison.OrdinalIgnoreCase));
        return student == null ? null : gateway.Select(student, assigned);
    }
}
