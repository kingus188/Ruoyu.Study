using Ruoyu.Study.PortalAuthBff.Shared.Services;
using AssistantWebApi.Database;

namespace AssistantWebApi.Services;

/// <summary>
/// <see cref="IRoleStore"/> adapter for assistant_portal. Wraps the existing
/// <see cref="AssistantDbService"/> (synchronous, in-process) and exposes it through
/// the shared async interface consumed by <c>PortalSsoControllerBase</c>.
/// </summary>
public sealed class AssistantRoleStore : IRoleStore
{
    private readonly AssistantDbService _assistantDb;

    public AssistantRoleStore(AssistantDbService assistantDb)
    {
        _assistantDb = assistantDb;
    }

    public Task<bool> IsRoleByUserIdAsync(string userId, CancellationToken ct = default)
        => Task.FromResult(_assistantDb.IsAssistantByUserId(userId));

    public Task<bool> IsRoleByPhoneAsync(string phone, CancellationToken ct = default)
        => Task.FromResult(_assistantDb.IsAssistantByPhone(phone));

    public Task UpdateUserIdAsync(string phone, string userId, CancellationToken ct = default)
    {
        _assistantDb.UpdateUserId(phone, userId);
        return Task.CompletedTask;
    }
}
