using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.AdminConsole;
using AssistantWebApi.Database;
using AssistantWebApi.Database.Entity;

namespace AssistantWebApi.Controllers;

/// <summary>
/// Assistant administration in the Assistant Portal console (ADR-0030): list assistants, make a
/// SignaCore account an assistant with subjects, change subjects and revoke. Teaching Staff owns
/// the assistant records in this Portal's database.
/// </summary>
[ApiController]
[Route("assistant/api/console")]
[Authorize(Policy = AdminConsoleDefaults.PolicyName)]
public sealed class ConsoleAssistantsController(
    AssistantDbService assistants, AdminConsoleIdentityDirectory identity, ILogger<ConsoleAssistantsController> logger) : ControllerBase
{
    internal static readonly IReadOnlyList<(int Value, string Label)> Subjects =
        [(1, "语文"), (2, "数学"), (3, "英语"), (4, "物理"), (5, "化学"), (6, "生物"), (7, "历史"), (8, "地理"), (9, "政治")];

    [HttpGet("subjects")]
    public ObjectResult SubjectOptions() => AdminConsoleResults.Ok(Subjects.Select(s => new { value = s.Value, label = s.Label }));

    [HttpGet("assistants")]
    public async Task<ObjectResult> List([FromQuery] string? keyword, [FromQuery] int? subject, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct)
    {
        if (subject is not null and not (>= 1 and <= 9)) return AdminConsoleResults.Invalid("学科不正确");
        var current = Math.Max(page ?? 1, 1);
        var size = pageSize is > 0 ? Math.Min(pageSize.Value, 100) : 20;
        var (items, total) = assistants.GetAssistantsPage(Blank(keyword), subject, current, size);

        // Names and phones the assistant record lacks come from SignaCore, as Ruoyu.Admin showed them.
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
    /// Makes a SignaCore account an assistant. The account must exist, be active and have a phone
    /// (assistant records are unique by phone). A legacy assistant added by that phone without an
    /// account is linked instead, as Assistant Portal's own by-user endpoint does.
    /// </summary>
    [HttpPost("assistants")]
    public async Task<ObjectResult> Grant([FromBody] GrantConsoleAssistantRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.UserId, out _)) return AdminConsoleResults.Invalid("请选择一个账户");
        if (CheckSubjects(request.Subjects) is { } invalid) return invalid;
        var subjects = request.Subjects!.Distinct().ToList();

        var accounts = await identity.GetManyAsync([request.UserId!], ct);
        if (accounts is null) return AdminConsoleResults.Fail(502, "identity_unavailable", "账户服务暂时不可用，请稍后重试");
        var account = accounts.FirstOrDefault(a => string.Equals(a.UserId, request.UserId, StringComparison.OrdinalIgnoreCase));
        if (account is null) return AdminConsoleResults.Invalid("账户不存在");
        if (account.IsActive == false) return AdminConsoleResults.Invalid("这个账户已停用");
        if (string.IsNullOrWhiteSpace(account.Phone)) return AdminConsoleResults.Invalid("这个账户没有绑定手机号，不能设为助教");

        // SignaCore's own spelling of the id, which sign-in later compares against.
        var userId = account.UserId;
        if (assistants.GetByUserId(userId) is not null) return AdminConsoleResults.Fail(409, "already_assistant", "这个账户已经是助教");

        var byPhone = assistants.GetByPhone(account.Phone);
        if (byPhone is not null)
        {
            if (!string.IsNullOrWhiteSpace(byPhone.UserId))
                return AdminConsoleResults.Fail(409, "phone_in_use", "这个手机号已经属于另一名助教");
            try
            {
                assistants.UpdateUserId(account.Phone, userId);
            }
            catch (DbUpdateException)
            {
                // Another administrator linked the same account at the same moment.
                return AdminConsoleResults.Fail(409, "already_assistant", "这个账户刚刚已被设为助教，请刷新后查看");
            }
            var linked = assistants.SetSubjectsByUserId(userId, subjects);
            logger.LogInformation("Console linked assistant: UserId={UserId}, Admin={Admin}", userId, Admin());
            return AdminConsoleResults.Ok(Present(linked ?? byPhone, account));
        }

        try
        {
            var assistant = assistants.AddAssistantByUserId(userId, subjects, account.Phone, account.DisplayName ?? account.Username);
            logger.LogInformation("Console granted assistant: UserId={UserId}, Admin={Admin}", userId, Admin());
            return AdminConsoleResults.Ok(Present(assistant, account));
        }
        catch (DbUpdateException)
        {
            // Another administrator granted the same account or phone at the same moment.
            return AdminConsoleResults.Fail(409, "already_assistant", "这个账户或手机号刚刚已被设为助教，请刷新后查看");
        }
    }

    // The account id is passed on as the assistant record stores it (SignaCore's spelling).
    [HttpPut("assistants/{userId}/subjects")]
    public ObjectResult SetSubjects(string userId, [FromBody] SetConsoleAssistantSubjectsRequest request)
    {
        if (!Guid.TryParse(userId, out _)) return AdminConsoleResults.Invalid("账户编号格式不正确");
        if (CheckSubjects(request.Subjects) is { } invalid) return invalid;
        var assistant = assistants.SetSubjectsByUserId(userId, request.Subjects!.Distinct().ToList());
        return assistant is null ? AdminConsoleResults.NotFound("助教不存在，可能已被移除") : AdminConsoleResults.Ok(Present(assistant, null));
    }

    [HttpDelete("assistants/{userId}")]
    public ObjectResult Revoke(string userId)
    {
        if (!Guid.TryParse(userId, out _)) return AdminConsoleResults.Invalid("账户编号格式不正确");
        if (!assistants.RemoveAssistantByUserId(userId)) return AdminConsoleResults.NotFound("助教不存在，可能已被移除");
        logger.LogInformation("Console revoked assistant: UserId={UserId}, Admin={Admin}", userId, Admin());
        return AdminConsoleResults.Ok();
    }

    /// <summary>Removes a legacy assistant added by phone that has no SignaCore account linked yet.</summary>
    [HttpDelete("assistants/by-phone/{phone}")]
    public ObjectResult RevokeByPhone(string phone)
    {
        if (phone.Length != 11 || !phone.All(char.IsAsciiDigit)) return AdminConsoleResults.Invalid("手机号格式不正确");
        var assistant = assistants.GetByPhone(phone);
        if (assistant is null) return AdminConsoleResults.NotFound("助教不存在，可能已被移除");
        if (!string.IsNullOrWhiteSpace(assistant.UserId))
            return AdminConsoleResults.Fail(409, "linked_assistant", "这名助教已关联账户，请按账户移除");
        assistants.RemoveAssistant(phone);
        logger.LogInformation("Console revoked phone-only assistant, Admin={Admin}", Admin());
        return AdminConsoleResults.Ok();
    }

    /// <summary>SignaCore account search, marking accounts that already are assistants.</summary>
    [HttpGet("identity-accounts")]
    public async Task<ObjectResult> SearchAccounts([FromQuery] string? keyword, CancellationToken ct)
    {
        var trimmed = keyword?.Trim() ?? string.Empty;
        if (trimmed.Length < 2) return AdminConsoleResults.Invalid("请至少输入 2 个字符");
        if (trimmed.Length > 64) return AdminConsoleResults.Invalid("搜索内容过长");

        var found = await identity.SearchAsync(trimmed, ct);
        if (found is null) return AdminConsoleResults.Fail(502, "identity_unavailable", "账户服务暂时不可用，请稍后重试");
        var existing = assistants.GetAssistantUserIds(found.Select(a => a.UserId).ToList());
        return AdminConsoleResults.Ok(new { items = found.Select(a => new { a.UserId, a.Username, a.DisplayName, a.Phone, a.IsActive, isAssistant = existing.Contains(a.UserId) }) });
    }

    private string Admin() => User.FindFirst("sub")?.Value ?? "-";

    private static object Present(AssistantAccount t, ConsoleIdentityAccount? account) => new
    {
        t.Id,
        t.UserId,
        phone = string.IsNullOrWhiteSpace(t.Phone) ? account?.Phone : t.Phone,
        username = string.IsNullOrWhiteSpace(t.Username) ? account?.DisplayName ?? account?.Username : t.Username,
        subjects = t.Subjects.Select(s => s.Subject).OrderBy(s => s).ToList(),
        // Shown as recorded; sign-in does not read it (see the module page).
        t.IsActive,
        createdAt = t.CreatedAt.ToUnixTimeSeconds(),
    };

    private static ObjectResult? CheckSubjects(IReadOnlyList<int>? subjects)
    {
        if (subjects is not { Count: > 0 }) return AdminConsoleResults.Invalid("请至少选择一个学科");
        return subjects.Any(s => s is < 1 or > 9) ? AdminConsoleResults.Invalid("学科不正确") : null;
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed record GrantConsoleAssistantRequest(string? UserId, IReadOnlyList<int>? Subjects);

public sealed record SetConsoleAssistantSubjectsRequest(IReadOnlyList<int>? Subjects);
