using WebApi.Services;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace WebApi.Mcp;

// Constructed only after device authentication, role and current account-link checks.
internal sealed record ProviderAccess(McpGrants.Grant Grant, TeacherMembership Membership,
    string CorrelationId, Func<CancellationToken, Task<bool>> StillGrantedAsync)
{
    internal IEmendaHttpClient? Exams { get; init; }
    internal Func<int, CancellationToken, Task<bool>>? RecheckExamAsync { get; init; }
    internal int? ExamSubject { get; init; }
    internal Guid Invocation { get; init; } = Guid.NewGuid();
}
