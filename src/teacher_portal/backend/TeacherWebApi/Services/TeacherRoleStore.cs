using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Database;

namespace TeacherWebApi.Services;

/// <summary>
/// <see cref="IRoleStore"/> adapter for teacher_portal. Wraps the existing
/// <see cref="TeacherDbService"/> (synchronous, in-process) and exposes it through
/// the shared async interface consumed by <c>PortalSsoControllerBase</c>.
/// </summary>
public sealed class TeacherRoleStore : IRoleStore
{
    private readonly TeacherDbService _teacherDb;

    public TeacherRoleStore(TeacherDbService teacherDb)
    {
        _teacherDb = teacherDb;
    }

    public Task<bool> IsRoleByUserIdAsync(string userId, CancellationToken ct = default)
        => Task.FromResult(_teacherDb.IsTeacherByUserId(userId));

    public Task<bool> IsRoleByPhoneAsync(string phone, CancellationToken ct = default)
        => Task.FromResult(_teacherDb.IsTeacherByPhone(phone));

    public Task UpdateUserIdAsync(string phone, string userId, CancellationToken ct = default)
    {
        _teacherDb.UpdateUserId(phone, userId);
        return Task.CompletedTask;
    }
}
