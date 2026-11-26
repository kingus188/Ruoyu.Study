using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Services;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

/// <summary>
/// 教师管理学生生词本（ADR-0027）：校验教师身份、英语学科与管辖学生后，以 teacher actor 转发 Student。
/// 教师可以查看、加词、移除该学生的任何条目；释义投稿与学生一样进入 Lexarbor 审核。
/// The teacher can also edit and resubmit any rejected word of the student; Student checks that it is rejected.
/// Photo import: one JPEG or PNG is forwarded for a preview and kept nowhere; the confirmed candidates use the add route.
/// </summary>
[ApiController]
[Authorize]
[Route("api/admin/vocabulary")]
public sealed class AdminVocabularyNotebookController(
    TeacherVocabularyAuthorization authorization, VocabularyNotebookProxyService notebook, VocabularyPhotoImportJobs imports) : ControllerBase
{
    [HttpGet("students/{studentId}/notebook/word-family/sources")]
    public async Task<IActionResult> FamilySourcesAsync(string studentId, string? q, int? page, int? size, CancellationToken ct)
    {
        var (student, denied) = await VerifyAsync(studentId, ct);
        if (denied != null) return denied;
        var filters = VocabularyFamilyRequest.SourceFilters(q, page, size);
        return filters is null ? Invalid() : await notebook.SendAsync(HttpMethod.Get,
            $"students/{student}/word-family/sources?actor=teacher&teacherId={TeacherId()}&{filters}", null, ct);
    }

    [HttpGet("students/{studentId}/notebook/word-family/candidates")]
    public async Task<IActionResult> FamilyCandidatesAsync(string studentId, string? wordKey, CancellationToken ct)
    {
        var (student, denied) = await VerifyAsync(studentId, ct);
        if (denied != null) return denied;
        if (!VocabularyFamilyRequest.ValidWordKey(wordKey)) return Invalid();
        return await notebook.SendAsync(HttpMethod.Get,
            $"students/{student}/word-family/candidates?actor=teacher&teacherId={TeacherId()}&wordKey={Uri.EscapeDataString(wordKey!)}", null, ct);
    }

    [HttpPost("students/{studentId}/notebook/word-family/items")]
    [RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> FamilyItemsAsync(string studentId, [FromBody] VocabularyFamilyRequest request, CancellationToken ct)
    {
        var (student, denied) = await VerifyAsync(studentId, ct);
        if (denied != null) return denied;
        var body = request.ToBody(Actor());
        return body is null ? Invalid() : await notebook.SendAsync(HttpMethod.Post,
            $"students/{student}/word-family/items", body, ct);
    }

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
        var body = await BodyAsync(AddFields, ct);
        if (body == null || !body.ContainsKey("word") || (!body.ContainsKey("meaningId") && !body.ContainsKey("meaning"))) return Invalid();
        body["actor"] = Actor();
        return await notebook.SendAsync(HttpMethod.Post, $"students/{student}/notebook/items", body, ct);
    }

    /// <summary>Edits a rejected word: word and meaning are required, partOfSpeech is optional.</summary>
    [HttpPost("students/{studentId}/notebook/items/{itemId}/resubmit")]
    public async Task<IActionResult> ResubmitAsync(string studentId, string itemId, CancellationToken ct)
    {
        var (student, denied) = await VerifyAsync(studentId, ct);
        if (denied != null) return denied;
        if (!Guid.TryParse(itemId, out var item) || item == Guid.Empty) return Invalid();
        var body = await BodyAsync(ResubmitFields, ct);
        if (body == null || !body.ContainsKey("word") || !body.ContainsKey("meaning")) return Invalid();
        body["actor"] = Actor();
        return await notebook.SendAsync(HttpMethod.Post, $"students/{student}/notebook/items/{item}/resubmit", body, ct);
    }

    /// <summary>
    /// Photo import preview (ADR-0027): multipart with exactly one JPEG or PNG <c>file</c> part of at most 20 MB. The
    /// teacher and the managed English student are verified before the photo is read or forwarded.
    /// </summary>
    [HttpPost("students/{studentId}/notebook/photo")]
    [RequestSizeLimit(VocabularyNotebookProxyService.MaxPhotoBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = VocabularyNotebookProxyService.MaxPhotoBytes + 1024 * 1024)]
    public async Task<IActionResult> PhotoAsync(string studentId, CancellationToken ct)
    {
        var (student, denied) = await VerifyAsync(studentId, ct);
        if (denied != null) return denied;
        var photo = await VocabularyNotebookProxyService.ReadPhotoAsync(Request, ct);
        if (photo == null) return VocabularyNotebookProxyService.Error(400, "VOCAB_PHOTO_INVALID", "请上传一张 20 MB 以内的 JPG 或 PNG 图片");
        return await notebook.SendPhotoAsync($"students/{student}/notebook/photo", photo.Value, ct);
    }

    [HttpPut("students/{studentId}/notebook/photo")]
    [RequestSizeLimit(VocabularyNotebookProxyService.MaxPhotoBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = VocabularyNotebookProxyService.MaxPhotoBytes + 1024 * 1024)]
    public async Task<IActionResult> StartPhotoAsync(string studentId, CancellationToken ct, [FromQuery] Guid? importId = null)
    {
        var (student, denied) = await VerifyAsync(studentId, ct);
        if (denied != null) return denied;
        var photo = await VocabularyNotebookProxyService.ReadPhotoAsync(Request, ct);
        if (photo == null) return VocabularyNotebookProxyService.Error(400, "VOCAB_PHOTO_INVALID", "请上传一张 20 MB 以内的 JPG 或 PNG 图片");
        return imports.Start(PhotoOwner(student), (services, token) => services.GetRequiredService<VocabularyNotebookProxyService>()
            .SendPhotoAsync($"students/{student}/notebook/photo", photo.Value, token), ct, importId, Request.Form.Files[0].FileName);
    }

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpGet("students/{studentId}/notebook/photo")]
    public async Task<IActionResult> GetPhotoAsync(string studentId, CancellationToken ct, [FromQuery] Guid? importId = null)
    {
        var (student, denied) = await VerifyAsync(studentId, ct);
        return denied ?? imports.Get(PhotoOwner(student), importId);
    }

        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpGet("students/{studentId}/notebook/photo/tasks")]
    public async Task<IActionResult> ListPhotosAsync(string studentId, CancellationToken ct)
    {
        var (student, denied) = await VerifyAsync(studentId, ct);
        return denied ?? imports.List(PhotoOwner(student));
    }

    [HttpDelete("students/{studentId}/notebook/photo/{id:guid}")]
    public async Task<IActionResult> ClosePhotoAsync(string studentId, Guid id, CancellationToken ct)
    {
        var (student, denied) = await VerifyAsync(studentId, ct);
        return denied ?? imports.Close(PhotoOwner(student), id);
    }

    [HttpPost("students/{studentId}/notebook/photo/{id:guid}/confirm")]
    public async Task<IActionResult> ConfirmPhotoAsync(string studentId, Guid id,
        [FromBody] VocabularyPhotoImportJobs.Confirmation confirmation, CancellationToken ct)
    {
        var (student, denied) = await VerifyAsync(studentId, ct);
        if (denied != null) return denied;
        var owner = PhotoOwner(student);
        return imports.Confirm(owner, id, confirmation, (services, body, token) =>
        {
            body["actor"] = new JsonObject { ["type"] = "teacher", ["teacherId"] = owner.AccountId };
            return services.GetRequiredService<VocabularyNotebookProxyService>()
                .SendAsync(HttpMethod.Post, $"students/{student}/notebook/items", body, token);
        }, ct);
    }

    private VocabularyPhotoImportJobs.Owner PhotoOwner(Guid student) => new(TeacherId().ToString(), student.ToString());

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
        ["teacherId"] = TeacherId().ToString(),
    };

    private Guid TeacherId() => Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")!.Value);

    private static readonly HomeworkJsonParser.FieldDefinition[] AddFields =
    [
        new("word", HomeworkJsonParser.FieldType.String),
        new("meaningId", HomeworkJsonParser.FieldType.String),
        new("partOfSpeech", HomeworkJsonParser.FieldType.String),
        new("meaning", HomeworkJsonParser.FieldType.String),
    ];

    private static readonly HomeworkJsonParser.FieldDefinition[] ResubmitFields =
    [
        new("word", HomeworkJsonParser.FieldType.String),
        new("partOfSpeech", HomeworkJsonParser.FieldType.String),
        new("meaning", HomeworkJsonParser.FieldType.String),
    ];

    /// <summary>Only the listed fields are kept; an invalid body, or fields repeated in another case, give null.</summary>
    private async Task<JsonObject?> BodyAsync(HomeworkJsonParser.FieldDefinition[] fields, CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var raw = await reader.ReadToEndAsync(ct);
        HomeworkJsonParser.ParseResult parsed;
        try { parsed = HomeworkJsonParser.Parse(raw, fields, false); }
        catch (ArgumentException) { return null; }
        return parsed.IsValid ? parsed.Normalized : null;
    }

    private static IActionResult Invalid() => VocabularyNotebookProxyService.Error(400, "VOCAB_INVALID_REQUEST", "请求参数无效");
}
