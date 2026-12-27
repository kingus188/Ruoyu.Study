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

    internal ProviderAccess For(ProviderContract provider) => this with
    {
        Membership = Membership with { Subjects = [.. Membership.Subjects] },
        Grant = Grant with
        {
            Phone = null, DeviceSuffix = string.Empty,
            Tools = Grant.Tools.Intersect(provider.Permissions, StringComparer.Ordinal).ToArray()
        },
        // Only the gateway performs paper lookup. The Emenda adapter may recheck its signed delegation.
        Exams = null,
        RecheckExamAsync = provider.Key == "emenda" ? RecheckExamAsync : null,
        ExamSubject = provider.Key == "emenda" ? ExamSubject : null
    };
}
