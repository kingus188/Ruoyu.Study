using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.AdminConsole;
using TeacherWebApi.Database;
using TeacherWebApi.Database.Entity;

namespace TeacherWebApi.Controllers;

/// <summary>
/// Teacher administration in the Teacher Portal console (ADR-0030): list teachers, make a
/// SignaCore account a teacher with subjects, change subjects and revoke. Teaching Staff owns
/// the teacher records in this Portal's database.
/// </summary>
[ApiController]
[Route("teacher/api/console")]
[Authorize(Policy = AdminConsoleDefaults.PolicyName)]
public sealed class ConsoleTeachersController(
    TeacherDbService teachers, AdminConsoleIdentityDirectory identity, ILogger<ConsoleTeachersController> logger) : ControllerBase
{
    internal static readonly IReadOnlyList<(int Value, string Label)> Subjects =
        [(1, "语文"), (2, "数学"), (3, "英语"), (4, "物理"), (5, "化学"), (6, "生物"), (7, "历史"), (8, "地理"), (9, "政治")];

    [HttpGet("subjects")]
    public ObjectResult SubjectOptions() => AdminConsoleResults.Ok(Subjects.Select(s => new { value = s.Value, label = s.Label }));

    [HttpGet("teachers")]
    public async Task<ObjectResult> List([FromQuery] string? keyword, [FromQuery] int? subject, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct)
    {
        if (subject is not null and not (>= 1 and <= 9)) return AdminConsoleResults.Invalid("学科不正确");
        var current = Math.Max(page ?? 1, 1);
        var size = pageSize is > 0 ? Math.Min(pageSize.Value, 100) : 20;
        var (items, total) = teachers.GetTeachersPage(Blank(keyword), subject, current, size);

        // Names and phones the teacher record lacks come from SignaCore.
        var ids = items.Where(t => !string.IsNullOrEmpty(t.UserId)).Select(t => t.UserId!).Distinct().ToList();
        var accounts = (await identity.GetManyAsync(ids, ct) ?? [])
            .GroupBy(a => a.UserId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        return AdminConsoleResults.Ok(new
        {
            items = items.Select(t => Present(t, t.UserId is { } id ? accounts.GetValueOrDefault(id) : null)),
            total,
            page = current,
            pageSize = size,
        });
    }

    /// <summary>
    /// Makes a SignaCore account a teacher. The account must exist, be active and have a phone
    /// (teacher records are unique by phone). A legacy teacher added by that phone without an
    /// account is linked instead, as Teacher Portal's own by-user endpoint does.
    /// </summary>
    [HttpPost("teachers")]
    public async Task<ObjectResult> Grant([FromBody] GrantConsoleTeacherRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.UserId, out _)) return AdminConsoleResults.Invalid("请选择一个账户");
        if (CheckSubjects(request.Subjects) is { } invalid) return invalid;
        var subjects = request.Subjects!.Distinct().ToList();

        var accounts = await identity.GetManyAsync([request.UserId!], ct);
        if (accounts is null) return AdminConsoleResults.Fail(502, "identity_unavailable", "账户服务暂时不可用，请稍后重试");
        var account = accounts.FirstOrDefault(a => string.Equals(a.UserId, request.UserId, StringComparison.OrdinalIgnoreCase));
        if (account is null) return AdminConsoleResults.Invalid("账户不存在");
        if (account.IsActive == false) return AdminConsoleResults.Invalid("这个账户已停用");
        if (string.IsNullOrWhiteSpace(account.Phone)) return AdminConsoleResults.Invalid("这个账户没有绑定手机号，不能设为教师");

        // SignaCore's own spelling of the id, which sign-in later compares against.
        var userId = account.UserId;
        if (teachers.GetByUserId(userId) is not null) return AdminConsoleResults.Fail(409, "already_teacher", "这个账户已经是教师");

        var byPhone = teachers.GetByPhone(account.Phone);
        if (byPhone is not null)
        {
            if (!string.IsNullOrWhiteSpace(byPhone.UserId))
                return AdminConsoleResults.Fail(409, "phone_in_use", "这个手机号已经属于另一名教师");
            try
            {
                teachers.UpdateUserId(account.Phone, userId);
            }
            catch (DbUpdateException)
            {
                // Another administrator linked the same account at the same moment.
                return AdminConsoleResults.Fail(409, "already_teacher", "这个账户刚刚已被设为教师，请刷新后查看");
            }
            var linked = teachers.SetSubjectsByUserId(userId, subjects);
            logger.LogInformation("Console linked teacher: UserId={UserId}, Admin={Admin}", userId, Admin());
            return AdminConsoleResults.Ok(Present(linked ?? byPhone, account));
        }

        try
        {
            var teacher = teachers.AddTeacherByUserId(userId, subjects, account.Phone, account.DisplayName ?? account.Username);
            logger.LogInformation("Console granted teacher: UserId={UserId}, Admin={Admin}", userId, Admin());
            return AdminConsoleResults.Ok(Present(teacher, account));
        }
        catch (DbUpdateException)
        {
            // Another administrator granted the same account or phone at the same moment.
            return AdminConsoleResults.Fail(409, "already_teacher", "这个账户或手机号刚刚已被设为教师，请刷新后查看");
        }
    }

    // The account id is passed on as the teacher record stores it (SignaCore's spelling).
    [HttpPut("teachers/{userId}/subjects")]
    public ObjectResult SetSubjects(string userId, [FromBody] SetConsoleTeacherSubjectsRequest request)
    {
        if (!Guid.TryParse(userId, out _)) return AdminConsoleResults.Invalid("账户编号格式不正确");
        if (CheckSubjects(request.Subjects) is { } invalid) return invalid;
        var teacher = teachers.SetSubjectsByUserId(userId, request.Subjects!.Distinct().ToList());
        return teacher is null ? AdminConsoleResults.NotFound("教师不存在，可能已被移除") : AdminConsoleResults.Ok(Present(teacher, null));
    }

    [HttpPut("teachers/{userId}/student-access")]
    public ObjectResult SetStudentAccess(string userId, [FromBody] SetStudentAccessRequest request)
    {
        if (!Guid.TryParse(userId, out _) || request.Enabled == null)
            return AdminConsoleResults.Invalid("请选择账户并指定学生端权限");
        if (!teachers.SetStudentPortalAccess(userId, request.Enabled.Value))
            return AdminConsoleResults.NotFound("教师不存在，可能已被移除");
        logger.LogInformation("Console set student portal access: UserId={UserId}, Enabled={Enabled}, Admin={Admin}", userId, request.Enabled, Admin());
        return AdminConsoleResults.Ok();
    }

    [HttpDelete("teachers/{userId}")]
    public ObjectResult Revoke(string userId)
    {
        if (!Guid.TryParse(userId, out _)) return AdminConsoleResults.Invalid("账户编号格式不正确");
        if (!teachers.RemoveTeacherByUserId(userId)) return AdminConsoleResults.NotFound("教师不存在，可能已被移除");
        logger.LogInformation("Console revoked teacher: UserId={UserId}, Admin={Admin}", userId, Admin());
        return AdminConsoleResults.Ok();
    }

    /// <summary>Removes a legacy teacher added by phone that has no SignaCore account linked yet.</summary>
    [HttpDelete("teachers/by-phone/{phone}")]
    public ObjectResult RevokeByPhone(string phone)
    {
        if (phone.Length != 11 || !phone.All(char.IsAsciiDigit)) return AdminConsoleResults.Invalid("手机号格式不正确");
        var teacher = teachers.GetByPhone(phone);
        if (teacher is null) return AdminConsoleResults.NotFound("教师不存在，可能已被移除");
        if (!string.IsNullOrWhiteSpace(teacher.UserId))
            return AdminConsoleResults.Fail(409, "linked_teacher", "这名教师已关联账户，请按账户移除");
        teachers.RemoveTeacher(phone);
        logger.LogInformation("Console revoked phone-only teacher, Admin={Admin}", Admin());
        return AdminConsoleResults.Ok();
    }

    /// <summary>SignaCore account search, marking accounts that already are teachers.</summary>
    [HttpGet("identity-accounts")]
    public async Task<ObjectResult> SearchAccounts([FromQuery] string? keyword, CancellationToken ct)
    {
        var trimmed = keyword?.Trim() ?? string.Empty;
        if (trimmed.Length < 2) return AdminConsoleResults.Invalid("请至少输入 2 个字符");
        if (trimmed.Length > 64) return AdminConsoleResults.Invalid("搜索内容过长");

        var found = await identity.SearchAsync(trimmed, ct);
        if (found is null) return AdminConsoleResults.Fail(502, "identity_unavailable", "账户服务暂时不可用，请稍后重试");
        var existing = teachers.GetTeacherUserIds(found.Select(a => a.UserId).ToList());
        return AdminConsoleResults.Ok(new { items = found.Select(a => new { a.UserId, a.Username, a.DisplayName, a.Phone, a.IsActive, isTeacher = existing.Contains(a.UserId) }) });
    }

    private string Admin() => User.FindFirst("sub")?.Value ?? "-";

    private static object Present(TeacherAccount t, ConsoleIdentityAccount? account) => new
    {
        t.Id,
        t.StudentPortalEnabled,
        t.UserId,
        phone = string.IsNullOrWhiteSpace(t.Phone) ? account?.Phone : t.Phone,
        username = string.IsNullOrWhiteSpace(t.Username) ? account?.DisplayName ?? account?.Username : t.Username,
        subjects = t.Subjects.Select(s => s.Subject).OrderBy(s => s).ToList(),
        createdAt = t.CreatedAt.ToUnixTimeSeconds(),
    };

    private static ObjectResult? CheckSubjects(IReadOnlyList<int>? subjects)
    {
        if (subjects is not { Count: > 0 }) return AdminConsoleResults.Invalid("请至少选择一个学科");
        return subjects.Any(s => s is < 1 or > 9) ? AdminConsoleResults.Invalid("学科不正确") : null;
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed record GrantConsoleTeacherRequest(string? UserId, IReadOnlyList<int>? Subjects);

public sealed record SetConsoleTeacherSubjectsRequest(IReadOnlyList<int>? Subjects);

public sealed record SetStudentAccessRequest(bool? Enabled);
