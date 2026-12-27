using WebApi.Services;

namespace WebApi.Mcp;

// Constructed only after device authentication, role and current account-link checks.
internal sealed record ProviderAccess(McpGrants.Grant Grant, TeacherMembership Membership,
    string CorrelationId, Func<CancellationToken, Task<bool>> StillGrantedAsync);
