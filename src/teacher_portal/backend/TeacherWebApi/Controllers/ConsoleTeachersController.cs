using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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
    public ObjectResult List([FromQuery] string? keyword, [FromQuery] int? subject, [FromQuery] int? page, [FromQuery] int? pageSize)
    {
        var current = Math.Max(page ?? 1, 1);
        var size = pageSize is > 0 ? Math.Min(pageSize.Value, 100) : 20;
        var (items, total) = teachers.GetTeachersPage(Blank(keyword), subject is >= 1 and <= 9 ? subject : null, current, size);
        return AdminConsoleResults.Ok(new { items = items.Select(Present), total, page = current, pageSize = size });
    }

    /// <summary>Makes a SignaCore account a teacher. Phone and name come from SignaCore when it answers.</summary>
    [HttpPost("teachers")]
    public async Task<ObjectResult> Grant([FromBody] GrantConsoleTeacherRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.UserId, out var userGuid)) return AdminConsoleResults.Invalid("请选择一个账户");
        if (CheckSubjects(request.Subjects) is { } invalid) return invalid;
        var userId = userGuid.ToString("D");
        if (teachers.GetByUserId(userId) is not null) return AdminConsoleResults.Fail(409, "already_teacher", "这个账户已经是教师");

        var account = (await identity.GetManyAsync([userId], ct))?.FirstOrDefault(a => string.Equals(a.UserId, userId, StringComparison.OrdinalIgnoreCase));
        var teacher = teachers.AddTeacherByUserId(userId, request.Subjects!.Distinct().ToList(), account?.Phone, account?.Username ?? account?.DisplayName);
        logger.LogInformation("Console granted teacher: UserId={UserId}", userId);
        return AdminConsoleResults.Ok(Present(teacher));
    }

    [HttpPut("teachers/{userId:guid}/subjects")]
    public ObjectResult SetSubjects(Guid userId, [FromBody] SetConsoleTeacherSubjectsRequest request)
    {
        if (CheckSubjects(request.Subjects) is { } invalid) return invalid;
        var teacher = teachers.SetSubjectsByUserId(userId.ToString("D"), request.Subjects!.Distinct().ToList());
        return teacher is null ? AdminConsoleResults.NotFound("教师不存在，可能已被移除") : AdminConsoleResults.Ok(Present(teacher));
    }

    [HttpDelete("teachers/{userId:guid}")]
    public ObjectResult Revoke(Guid userId)
    {
        if (!teachers.RemoveTeacherByUserId(userId.ToString("D"))) return AdminConsoleResults.NotFound("教师不存在，可能已被移除");
        logger.LogInformation("Console revoked teacher: UserId={UserId}", userId);
        return AdminConsoleResults.Ok();
    }

    /// <summary>Removes a teacher added by phone before SignaCore accounts were linked (no user id yet).</summary>
    [HttpDelete("teachers/by-phone/{phone}")]
    public ObjectResult RevokeByPhone(string phone)
    {
        if (phone.Length != 11 || !phone.All(char.IsAsciiDigit)) return AdminConsoleResults.Invalid("手机号格式不正确");
        return teachers.RemoveTeacher(phone) ? AdminConsoleResults.Ok() : AdminConsoleResults.NotFound("教师不存在，可能已被移除");
    }

    /// <summary>SignaCore account search, marking accounts that already are teachers.</summary>
    [HttpGet("identity-accounts")]
    public async Task<ObjectResult> SearchAccounts([FromQuery] string? keyword, CancellationToken ct)
    {
        var trimmed = keyword?.Trim() ?? string.Empty;
        if (trimmed.Length < 2) return AdminConsoleResults.Invalid("请至少输入 2 个字符");
        if (trimmed.Length > 64) return AdminConsoleResults.Invalid("搜索内容过长");

        var found = await identity.SearchAsync(trimmed, ct);
        return found is null
            ? AdminConsoleResults.Fail(502, "identity_unavailable", "账户服务暂时不可用，请稍后重试")
            : AdminConsoleResults.Ok(new { items = found.Select(a => new { a.UserId, a.Username, a.DisplayName, a.Phone, a.IsActive, isTeacher = teachers.IsTeacherByUserId(a.UserId) }) });
    }

    private static object Present(TeacherAccount t) => new
    {
        t.Id,
        t.UserId,
        t.Phone,
        t.Username,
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
