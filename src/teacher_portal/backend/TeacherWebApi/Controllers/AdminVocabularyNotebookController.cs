using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Services;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

/// <summary>
/// 教师管理学生生词本（ADR-0027）：校验教师身份、英语学科与管辖学生后，以 teacher actor 转发 Student。
/// 教师可以查看、加词、移除该学生的任何条目；释义投稿与学生一样进入 Lexarbor 审核。
/// </summary>
[ApiController]
[Authorize]
[Route("api/admin/vocabulary")]
public sealed class AdminVocabularyNotebookController(
    TeacherVocabularyAuthorization authorization, VocabularyNotebookProxyService notebook) : ControllerBase
{
    [HttpGet("students/{studentId}/notebook")]
    public async Task<IActionResult> ListAsync(string studentId, CancellationToken ct)
    {
        var (student, denied) = await VerifyAsync(studentId, ct);
        if (denied != null) return denied;
        return await notebook.SendAsync(HttpMethod.Get, $"students/{student}/notebook", null, ct);
    }

    [HttpGet("notebook/search")]
    public async Task<IActionResult> SearchAsync([FromQuery] string? keyword, CancellationToken ct)
    {
        var (denied, _) = await authorization.ManagedStudentsAsync(User, ct);
        if (denied != null) return denied;
        var text = keyword?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 100) return Invalid();
        return await notebook.SendAsync(HttpMethod.Get, "notebook/search?keyword=" + Uri.EscapeDataString(text), null, ct);
    }

    /// <summary>meaningId 有值 = 引用已有释义（word 为搜索拼写）；否则 word + meaning（+ partOfSpeech）提交审核。</summary>
    [HttpPost("students/{studentId}/notebook/items")]
    public async Task<IActionResult> AddAsync(string studentId, CancellationToken ct)
    {
        var (student, denied) = await VerifyAsync(studentId, ct);
        if (denied != null) return denied;
        var body = await BodyAsync(ct);
        if (body == null) return Invalid();
        body["actor"] = Actor();
        return await notebook.SendAsync(HttpMethod.Post, $"students/{student}/notebook/items", body, ct);
    }

    [HttpPost("students/{studentId}/notebook/items/{itemId}/remove")]
    public async Task<IActionResult> RemoveAsync(string studentId, string itemId, CancellationToken ct)
    {
        var (student, denied) = await VerifyAsync(studentId, ct);
        if (denied != null) return denied;
        if (!Guid.TryParse(itemId, out var item) || item == Guid.Empty) return Invalid();
        return await notebook.SendAsync(HttpMethod.Post, $"students/{student}/notebook/items/{item}/remove",
            new JsonObject { ["actor"] = Actor() }, ct);
    }

    private async Task<(Guid Student, IActionResult? Denied)> VerifyAsync(string studentId, CancellationToken ct)
    {
        if (!Guid.TryParse(studentId, out var student) || student == Guid.Empty) return (Guid.Empty, Invalid());
        return (student, await authorization.VerifyAsync(User, student, ct));
    }

    // Verified by TeacherVocabularyAuthorization before any write is forwarded.
    private JsonObject Actor() => new()
    {
        ["type"] = "teacher",
        ["teacherId"] = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")!.Value).ToString(),
    };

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
        if (!parsed.IsValid || parsed.Normalized is not { } body) return null;
        if (!body.ContainsKey("word") || (!body.ContainsKey("meaningId") && !body.ContainsKey("meaning"))) return null;
        return body;
    }

    private static IActionResult Invalid() => VocabularyNotebookProxyService.Error(400, "VOCAB_INVALID_REQUEST", "请求参数无效");
}
