using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Services;
using WebApi.Services;

namespace WebApi.Controllers;

/// <summary>
/// 学生生词本（ADR-0027）：校验当前账户可访问 studentId 后转发 Student；actor 固定为 student，
/// 学生只能移除自己加入的词由 Student 判定。请求体只保留白名单字段。
/// </summary>
[ApiController]
[Authorize]
[Route("api/vocabulary/notebook")]
public sealed class VocabularyNotebookController(
    StudentAuthorizationService authorization, StudentVocabularyProxyService proxy) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> ListAsync(CancellationToken ct)
    {
        var (studentId, error) = await VerifyAsync(ct);
        if (error != null) return error;
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Get,
            $"students/{studentId}/notebook", null, ct));
    }

    [HttpGet("search")]
    public async Task<IActionResult> SearchAsync([FromQuery] string? keyword, CancellationToken ct)
    {
        var (_, error) = await VerifyAsync(ct);
        if (error != null) return error;
        var text = keyword?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 100) return Invalid();
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Get,
            "notebook/search?keyword=" + Uri.EscapeDataString(text), null, ct));
    }

    /// <summary>meaningId 有值 = 引用已有释义（word 为搜索拼写）；否则 word + meaning（+ partOfSpeech）提交审核。</summary>
    [HttpPost("items")]
    public async Task<IActionResult> AddAsync(CancellationToken ct)
    {
        var (studentId, error) = await VerifyAsync(ct);
        if (error != null) return error;
        var body = await BodyAsync(ct);
        if (body == null) return Invalid();
        body["actor"] = new JsonObject { ["type"] = "student" };
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Post,
            $"students/{studentId}/notebook/items", body, ct));
    }

    [HttpPost("items/{itemId}/remove")]
    public async Task<IActionResult> RemoveAsync(string itemId, CancellationToken ct)
    {
        var (studentId, error) = await VerifyAsync(ct);
        if (error != null) return error;
        if (!Guid.TryParse(itemId, out var id) || id == Guid.Empty) return Invalid();
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Post,
            $"students/{studentId}/notebook/items/{id}/remove", new JsonObject { ["actor"] = new JsonObject { ["type"] = "student" } }, ct));
    }

    private async Task<(string? StudentId, IActionResult? Error)> VerifyAsync(CancellationToken ct)
    {
        var values = Request.Query.Where(pair => pair.Key.Equals("studentId", StringComparison.OrdinalIgnoreCase))
            .SelectMany(pair => pair.Value).ToList();
        if (values.Count > 1) return (null, Invalid());
        var requested = values.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(requested)) return (null, Forbidden());
        if (!Guid.TryParse(requested, out var id) || id == Guid.Empty) return (null, Invalid());
        var verified = await authorization.ValidateAsync(User, requested, ct);
        if (verified == null || !Guid.TryParse(verified, out var canonical) || canonical == Guid.Empty) return (null, Forbidden());
        return (canonical.ToString(), null);
    }

    private async Task<JsonObject?> BodyAsync(CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var raw = await reader.ReadToEndAsync(ct);
        var fields = new[]
        {
            new HomeworkJsonParser.FieldDefinition("word", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("meaningId", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("partOfSpeech", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("meaning", HomeworkJsonParser.FieldType.String),
        };
        HomeworkJsonParser.ParseResult parsed;
        try { parsed = HomeworkJsonParser.Parse(raw, fields, false); }
        catch (ArgumentException) { return null; }
        if (!parsed.IsValid || parsed.Normalized == null) return null;
        var body = parsed.Normalized;
        if (!body.ContainsKey("word")) return null;
        if (!body.ContainsKey("meaningId") && !body.ContainsKey("meaning")) return null;
        return body;
    }

    private static IActionResult Fail(int status, string code, string message)
        => StudentVocabularyProxyService.ToResult(StudentVocabularyProxyService.Error(status, code, message));
    private static IActionResult Forbidden() => Fail(403, "VOCAB_PLAN_FORBIDDEN", "无权访问该学生的生词本");
    private static IActionResult Invalid() => Fail(400, "VOCAB_INVALID_REQUEST", "请求参数无效");
}
