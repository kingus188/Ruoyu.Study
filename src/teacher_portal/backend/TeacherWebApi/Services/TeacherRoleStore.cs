using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Database;

namespace TeacherWebApi.Services;

/// <summary>
/// <see cref="IRoleStore"/> adapter for teacher_portal. Wraps the existing
/// <see cref="TeacherDbService"/> and exposes it through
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
        => _teacherDb.IsTeacherByUserIdAsync(userId, ct);

    public Task<bool> IsRoleByPhoneAsync(string phone, CancellationToken ct = default)
        => _teacherDb.IsTeacherByPhoneAsync(phone, ct);

}
