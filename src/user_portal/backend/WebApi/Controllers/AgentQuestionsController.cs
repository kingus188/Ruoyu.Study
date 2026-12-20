using Ruoyu.Study.PortalAuthBff.Shared.OpenAgent;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using WebApi.Services;

namespace WebApi.Controllers;

public sealed class AgentQuestionsController(AgentGateway gateway, StudentAuthorizationService authorization,
    IStudentInfoFetcher students) : AgentQuestionsControllerBase(gateway)
{
    protected override async Task<bool> EligibleAsync(string account, CancellationToken ct)
        => (await students.FetchAsync(account, ct)).Count > 0;

    protected override async Task<AgentSelection?> ResolveAsync(string studentId, int? subject, CancellationToken ct)
    {
        if (subject.HasValue) return null;
        var student = await authorization.ResolveAsync(User, studentId, ct);
        return student == null ? null : gateway.Select(student, null);
    }
}
