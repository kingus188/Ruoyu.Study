using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.AdminConsole;
using WebApi.Services;

namespace WebApi.Controllers;

/// <summary>
/// Student administration in the User Portal console (ADR-0030): profiles, grades, Account
/// Mapping and Open Subjects. The Student service owns the data and every rule; the console
/// checks input so an administrator gets a clear message, then relays.
/// </summary>
[ApiController]
[Route("api/console")]
[Authorize(Policy = AdminConsoleDefaults.PolicyName)]
public sealed class ConsoleStudentsController(
    ConsoleStudentClient students, AdminConsoleIdentityDirectory identity, ILogger<ConsoleStudentsController> logger) : ControllerBase
{
    internal static readonly IReadOnlyList<(int Value, string Label)> Grades =
    [
        (1, "小学一年级"), (2, "小学二年级"), (3, "小学三年级"), (4, "小学四年级"), (5, "小学五年级"), (6, "小学六年级"),
        (7, "初中一年级"), (8, "初中二年级"), (9, "初中三年级"),
        (10, "高中一年级"), (11, "高中二年级"), (12, "高中三年级"),
    ];

    // Row subject reads per list page; Student answers each from its database.
    private const int SubjectReadConcurrency = 6;

    [HttpGet("students/options")]
    public Task<ObjectResult> Options(CancellationToken ct) => Run(async () =>
    {
        var subjects = await students.GetSubjectOptionsAsync(ct);
        return AdminConsoleResults.Ok(new
        {
            grades = Grades.Select(g => new { value = g.Value, label = g.Label }),
            subjects = subjects.Select(s => new { value = s.Value, label = s.DisplayName }),
        });
    });

    [HttpGet("students")]
    public Task<ObjectResult> List(
        [FromQuery] string? name, [FromQuery] int? grade, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) => Run(async () =>
    {
        var size = pageSize is > 0 ? Math.Min(pageSize.Value, 100) : 20;
        var result = await students.ListAsync(name, grade, Math.Max(page ?? 1, 1), size, ct);

        // A row whose subjects cannot be read shows them as unknown instead of failing the page.
        var subjects = new List<int>?[result.Items.Count];
        await Parallel.ForEachAsync(Enumerable.Range(0, result.Items.Count),
            new ParallelOptions { MaxDegreeOfParallelism = SubjectReadConcurrency, CancellationToken = ct },
            async (i, token) =>
            {
                try
                {
                    var open = await students.GetOpenSubjectsAsync(Guid.Parse(result.Items[i].Id), activeOnly: true, token);
                    subjects[i] = open.Select(o => o.Subject).ToList();
                }
                catch (ConsoleUpstreamException ex)
                {
                    logger.LogWarning("Console could not read open subjects: {Status}", ex.StatusCode?.ToString() ?? "unreachable");
                }
            });

        return AdminConsoleResults.Ok(new
        {
            items = result.Items.Select((s, i) => new
            {
                s.Id, s.Name, s.Grade, s.CreatedAt, openSubjects = subjects[i],
            }),
            total = result.TotalCount,
            page = result.Page,
            pageSize = result.PageSize,
        });
    });

    [HttpPost("students")]
    public Task<ObjectResult> Create([FromBody] CreateConsoleStudentRequest request, CancellationToken ct) => Run(async () =>
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (CheckProfile(name, request.Grade) is { } invalid) return invalid;
        var rawIds = (request.IdentityAccountIds ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).ToList();
        if (rawIds.Count == 0) return AdminConsoleResults.Invalid("请至少关联一个登录账户");
        if (rawIds.Any(id => !Guid.TryParse(id, out _))) return AdminConsoleResults.Invalid("账户编号格式不正确");
        // Student matches account ids exactly; store SignaCore's canonical lowercase form.
        var accountIds = rawIds.Select(id => Guid.Parse(id).ToString("D")).Distinct().ToList();
        if (CheckSubjects(request.OpenSubjects) is { } invalidSubjects) return invalidSubjects;

        var created = await students.CreateAsync(name, request.Grade, accountIds, ct);

        // Student creates the profile and its subjects in separate calls; report a partial result honestly.
        var subjectsSaved = true;
        if (request.OpenSubjects is { Count: > 0 } open)
        {
            try
            {
                var today = StudentToday();
                await students.SetOpenSubjectsAsync(Guid.Parse(created.Id),
                    open.Distinct().Select(s => new ConsoleOpenSubject(s, today, null, true)).ToList(), ct);
            }
            catch (ConsoleUpstreamException)
            {
                subjectsSaved = false;
            }
        }

        return AdminConsoleResults.Ok(new { created.Id, created.Name, created.Grade, subjectsSaved });
    });

    [HttpPut("students/{id:guid}")]
    public Task<ObjectResult> Update(Guid id, [FromBody] UpdateConsoleStudentRequest request, CancellationToken ct) => Run(async () =>
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (CheckProfile(name, request.Grade) is { } invalid) return invalid;
        await students.UpdateAsync(id, name, request.Grade, ct);
        return AdminConsoleResults.Ok();
    });

    [HttpDelete("students/{id:guid}")]
    public Task<ObjectResult> Delete(Guid id, CancellationToken ct) => Run(async () =>
    {
        await students.DeleteAsync(id, ct);
        return AdminConsoleResults.Ok();
    });

    [HttpGet("students/{id:guid}/accounts")]
    public Task<ObjectResult> Accounts(Guid id, CancellationToken ct) => Run(async () =>
    {
        var ids = await students.GetAccountIdsAsync(id, ct);
        var details = await identity.GetManyAsync(ids, ct);
        var byId = (details ?? []).GroupBy(a => a.UserId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        return AdminConsoleResults.Ok(new
        {
            accounts = ids.Select(accountId => byId.TryGetValue(accountId, out var a)
                ? a with { UserId = accountId }
                : new ConsoleIdentityAccount(accountId, null, null, null)),
            identityUnavailable = details is null,
        });
    });

    [HttpPost("students/{id:guid}/accounts")]
    public Task<ObjectResult> Link(Guid id, [FromBody] LinkConsoleAccountRequest request, CancellationToken ct) => Run(async () =>
    {
        if (!Guid.TryParse(request.IdentityAccountId, out var accountId)) return AdminConsoleResults.Invalid("账户编号格式不正确");
        await students.LinkAccountAsync(id, accountId.ToString("D"), ct);
        return AdminConsoleResults.Ok();
    });

    // The account id is passed on exactly as given: Student matches the stored form, which
    // older mappings may not have in canonical lowercase.
    [HttpDelete("students/{id:guid}/accounts/{accountId}")]
    public Task<ObjectResult> Unlink(Guid id, string accountId, CancellationToken ct) => Run(async () =>
    {
        if (!Guid.TryParse(accountId, out _)) return AdminConsoleResults.Invalid("账户编号格式不正确");
        await students.UnlinkAccountAsync(id, accountId, ct);
        return AdminConsoleResults.Ok();
    }, invalid: "无法解除：这个账户可能已经解除，或学生至少要保留一个关联账户");

    [HttpPut("students/{id:guid}/subjects")]
    public Task<ObjectResult> SetSubjects(Guid id, [FromBody] SetConsoleSubjectsRequest request, CancellationToken ct) => Run(async () =>
    {
        // An omitted list must not clear every subject; clearing takes an explicit [].
        if (request.Subjects is null) return AdminConsoleResults.Invalid("缺少学科列表");
        if (CheckSubjects(request.Subjects) is { } invalid) return invalid;

        // Subjects open today keep their start and end dates; newly opened ones start today by
        // Student's own (UTC) date, so they are open as soon as the save succeeds.
        var current = (await students.GetOpenSubjectsAsync(id, activeOnly: true, ct))
            .GroupBy(s => s.Subject).ToDictionary(g => g.Key, g => g.First());
        var today = StudentToday();
        var next = request.Subjects.Distinct()
            .Select(s => current.TryGetValue(s, out var kept) ? kept : new ConsoleOpenSubject(s, today, null, true))
            .ToList();

        await students.SetOpenSubjectsAsync(id, next, ct);
        return AdminConsoleResults.Ok();
    });

    [HttpGet("identity-accounts")]
    public async Task<ObjectResult> SearchAccounts([FromQuery] string? keyword, CancellationToken ct)
    {
        var trimmed = keyword?.Trim() ?? string.Empty;
        if (trimmed.Length < 2) return AdminConsoleResults.Invalid("请至少输入 2 个字符");
        if (trimmed.Length > 64) return AdminConsoleResults.Invalid("搜索内容过长");

        var found = await identity.SearchAsync(trimmed, ct);
        return found is null
            ? AdminConsoleResults.Fail(502, "identity_unavailable", "账户服务暂时不可用，请稍后重试")
            : AdminConsoleResults.Ok(new { items = found });
    }

    private static ObjectResult? CheckProfile(string name, int grade)
    {
        if (name.Length == 0) return AdminConsoleResults.Invalid("请填写学生姓名");
        if (name.Length > 100) return AdminConsoleResults.Invalid("学生姓名不能超过 100 个字");
        if (Grades.All(g => g.Value != grade)) return AdminConsoleResults.Invalid("请选择年级");
        return null;
    }

    private static ObjectResult? CheckSubjects(IReadOnlyList<int>? subjects)
        => subjects?.Any(s => s is < 1 or > 9) == true ? AdminConsoleResults.Invalid("学科不正确") : null;

    /// <summary>Student decides whether a subject is open by the UTC date, as Ruoyu.Admin did.</summary>
    private static string StudentToday()
        => DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private async Task<ObjectResult> Run(Func<Task<ObjectResult>> action, string? notFound = null, string? invalid = null)
    {
        try
        {
            return await action();
        }
        catch (ConsoleUpstreamException ex)
        {
            logger.LogWarning("Console Student call failed: {Status}", ex.StatusCode?.ToString() ?? "unreachable");
            return ex.StatusCode switch
            {
                HttpStatusCode.NotFound => AdminConsoleResults.NotFound(notFound ?? "学生不存在，可能已被删除"),
                HttpStatusCode.BadRequest or HttpStatusCode.Conflict
                    => AdminConsoleResults.Invalid(invalid ?? "学生服务没有接受这次修改，请检查后重试"),
                _ => AdminConsoleResults.Unavailable("学生服务暂时不可用，请稍后重试"),
            };
        }
    }
}

public sealed record CreateConsoleStudentRequest(string? Name, int Grade, IReadOnlyList<string>? IdentityAccountIds, IReadOnlyList<int>? OpenSubjects);

public sealed record UpdateConsoleStudentRequest(string? Name, int Grade);

public sealed record LinkConsoleAccountRequest(string? IdentityAccountId);

public sealed record SetConsoleSubjectsRequest(IReadOnlyList<int>? Subjects);
