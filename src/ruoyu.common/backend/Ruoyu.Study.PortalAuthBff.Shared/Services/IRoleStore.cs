namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

/// <summary>
/// Role-membership store abstraction used by <see cref="PortalSsoControllerBase"/> and by
/// <c>StaffPortalAuthorizationFilter</c> (staff check for shared controllers in staff portals).
/// Each portal registers a concrete implementation wrapping its
/// <c>XxxDbService</c> (<c>TeacherRoleStore</c> / <c>AssistantRoleStore</c>).
/// </summary>
public interface IRoleStore
{
    /// <summary>True if the user identified by <paramref name="userId"/> has the portal role.</summary>
    Task<bool> IsRoleByUserIdAsync(string userId, CancellationToken ct = default);

    /// <summary>True if the user identified by <paramref name="phone"/> has the portal role.</summary>
    Task<bool> IsRoleByPhoneAsync(string phone, CancellationToken ct = default);

    /// <summary>Associates <paramref name="userId"/> with <paramref name="phone"/> in the role store.</summary>
    Task UpdateUserIdAsync(string phone, string userId, CancellationToken ct = default);
}
