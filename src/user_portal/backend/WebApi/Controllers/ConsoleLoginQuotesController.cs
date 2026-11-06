using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.AdminConsole;
using WebApi.Services;

namespace WebApi.Controllers;

/// <summary>
/// The student sign-in page's rotation pool in the User Portal console: list, add by hand, ask the
/// AI for candidates and add the ones the administrator picks, switch lines on or off, delete.
/// Student owns the pool and its rules.
/// </summary>
[ApiController]
[Route("api/console/login-quotes")]
[Authorize(Policy = AdminConsoleDefaults.PolicyName)]
public sealed class ConsoleLoginQuotesController(ConsoleStudentClient students, ILogger<ConsoleLoginQuotesController> logger) : ControllerBase
{
    private const int MaxLength = 40;
    private const int MaxBatch = 50;

    [HttpGet]
    public Task<ObjectResult> List(CancellationToken ct) => Run(async () =>
    {
        var pool = await students.ListLoginQuotesAsync(ct);
        return AdminConsoleResults.Ok(new { items = pool.Items, aiConfigured = pool.AiConfigured, maxLength = MaxLength });
    });

    [HttpPost]
    public Task<ObjectResult> Add([FromBody] AddConsoleLoginQuotesRequest request, CancellationToken ct) => Run(async () =>
    {
        var source = request.Source ?? "manual";
        if (source is not ("manual" or "ai")) return AdminConsoleResults.Invalid("来源不正确");
        // Whitespace is collapsed as Student stores lines; Student keeps the final rules.
        var texts = (request.Texts ?? []).Select(t => string.Join(' ', (t ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))).ToList();
        if (texts.Count is 0 or > MaxBatch) return AdminConsoleResults.Invalid($"一次添加 1 到 {MaxBatch} 句");
        if (texts.Any(t => t.Length is < 2 or > MaxLength)) return AdminConsoleResults.Invalid($"每句 2 到 {MaxLength} 个字");
        var result = await students.AddLoginQuotesAsync(texts, source, ct);
        return AdminConsoleResults.Ok(new { added = result.Added, skipped = result.Skipped });
    });

    [HttpPut("{id:guid}")]
    public Task<ObjectResult> SetEnabled(Guid id, [FromBody] SetConsoleLoginQuoteRequest request, CancellationToken ct) => Run(async () =>
    {
        if (request.Enabled is not { } enabled) return AdminConsoleResults.Invalid("缺少启用状态");
        await students.SetLoginQuoteEnabledAsync(id, enabled, ct);
        return AdminConsoleResults.Ok();
    });

    [HttpDelete("{id:guid}")]
    public Task<ObjectResult> Delete(Guid id, CancellationToken ct) => Run(async () =>
    {
        await students.DeleteLoginQuoteAsync(id, ct);
        return AdminConsoleResults.Ok();
    });

    /// <summary>AI candidates only; nothing is stored until the administrator adds the ones they pick.</summary>
    [HttpPost("generate")]
    public Task<ObjectResult> Generate([FromBody] GenerateConsoleLoginQuotesRequest request, CancellationToken ct) => Run(async () =>
    {
        var count = request.Count ?? 10;
        if (count is < 1 or > 20) return AdminConsoleResults.Invalid("一次生成 1 到 20 句");
        var theme = string.IsNullOrWhiteSpace(request.Theme) ? null : request.Theme.Trim();
        if (theme?.Length > 60) return AdminConsoleResults.Invalid("主题不能超过 60 个字");
        try
        {
            return AdminConsoleResults.Ok(new { candidates = await students.GenerateLoginQuotesAsync(count, theme, ct) });
        }
        catch (ConsoleUpstreamException ex) when (ex.StatusCode == HttpStatusCode.ServiceUnavailable && ex.Message == "ai_not_configured")
        {
            return AdminConsoleResults.Fail(503, "ai_not_configured", "还没有配置 AI 服务，暂时只能手动添加");
        }
    });

    private async Task<ObjectResult> Run(Func<Task<ObjectResult>> action)
    {
        try
        {
            return await action();
        }
        catch (ConsoleUpstreamException ex)
        {
            logger.LogWarning("Console login quote call to Student failed: {Status}", ex.StatusCode?.ToString() ?? "unreachable");
            return ex.StatusCode switch
            {
                HttpStatusCode.NotFound => AdminConsoleResults.NotFound("这句激励语不存在，可能已被删除"),
                HttpStatusCode.BadRequest => AdminConsoleResults.Invalid("学生服务没有接受这次修改，请检查后重试"),
                _ => AdminConsoleResults.Unavailable("学生服务或 AI 服务暂时不可用，请稍后重试"),
            };
        }
    }
}

public sealed record AddConsoleLoginQuotesRequest(IReadOnlyList<string?>? Texts, string? Source);

public sealed record SetConsoleLoginQuoteRequest(bool? Enabled);

public sealed record GenerateConsoleLoginQuotesRequest(int? Count, string? Theme);
