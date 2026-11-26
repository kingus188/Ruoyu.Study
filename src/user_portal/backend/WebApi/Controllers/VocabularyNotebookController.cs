using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Services;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using WebApi.Services;

namespace WebApi.Controllers;

/// <summary>
/// 学生生词本（ADR-0027）：校验当前账户可访问 studentId 后转发 Student；actor 固定为 student，
/// 学生只能移除自己加入的词由 Student 判定。请求体只保留白名单字段。
/// A rejected word can be edited and resubmitted, including one a teacher added; Student checks that it is rejected.
/// Photo import: one JPEG or PNG is forwarded for a preview and kept nowhere; the confirmed candidates use the add route.
/// </summary>
[ApiController]
[Authorize]
[Route("api/vocabulary/notebook")]
public sealed class VocabularyNotebookController(
    StudentAuthorizationService authorization, StudentVocabularyProxyService proxy, VocabularyPhotoImportJobs imports) : ControllerBase
{
    [HttpGet("word-family/sources")]
    public async Task<IActionResult> FamilySourcesAsync(string? q, int? page, int? size, CancellationToken ct)
    {
        var (student, denied) = await VerifyAsync(ct);
        if (denied != null) return denied;
        var filters = VocabularyFamilyRequest.SourceFilters(q, page, size);
        return filters is null ? Invalid() : StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Get,
            $"students/{student}/word-family/sources?actor=student&{filters}", null, ct));
    }

    [HttpGet("word-family/candidates")]
    public async Task<IActionResult> FamilyCandidatesAsync(string? wordKey, CancellationToken ct)
    {
        var (student, denied) = await VerifyAsync(ct);
        if (denied != null) return denied;
        if (!VocabularyFamilyRequest.ValidWordKey(wordKey)) return Invalid();
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Get,
            $"students/{student}/word-family/candidates?actor=student&wordKey={Uri.EscapeDataString(wordKey!)}", null, ct));
    }

    [HttpPost("word-family/items")]
    [RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> FamilyItemsAsync([FromBody] VocabularyFamilyRequest request, CancellationToken ct)
    {
        var (student, denied) = await VerifyAsync(ct);
        if (denied != null) return denied;
        var body = request.ToBody(new JsonObject { ["type"] = "student" });
        return body is null ? Invalid() : StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Post,
            $"students/{student}/word-family/items", body, ct));
    }

    [HttpGet]
    public async Task<IActionResult> ListAsync(CancellationToken ct)
    {
        var (studentId, error) = await VerifyAsync(ct);
        if (error != null) return error;
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Get,
            $"students/{studentId}/notebook", null, ct));
    }

    [HttpGet("summary")]
    public async Task<IActionResult> SummaryAsync(CancellationToken ct)
    {
        var (studentId, error) = await VerifyAsync(ct);
        if (error != null) return error;
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Get,
            $"students/{studentId}/notebook/summary", null, ct));
    }

    [HttpGet("query")]
    public async Task<IActionResult> QueryAsync(CancellationToken ct, string? keyword = null,
        bool teacher = false, bool recent = false, bool rejected = false, int page = 1)
    {
        var (studentId, error) = await VerifyAsync(ct);
        if (error != null) return error;
        var text = keyword?.Trim() ?? string.Empty;
        if (text.Length > 100 || page < 1 || (text.Length == 0 && !teacher && !recent && !rejected)) return Invalid();
        var query = QueryString.Create("page", page.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (text.Length > 0) query = query.Add("keyword", text);
        if (teacher) query = query.Add("teacher", "true");
        if (recent) query = query.Add("recent", "true");
        if (rejected) query = query.Add("rejected", "true");
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Get,
            $"students/{studentId}/notebook/query{query}", null, ct));
    }

    public sealed record NotebookKey(string? WordKey, string? MeaningKey);
    public sealed record MembershipRequest(NotebookKey?[]? Keys);

    [HttpPost("membership")]
    public async Task<IActionResult> MembershipAsync([FromBody] MembershipRequest request, CancellationToken ct)
    {
        var (studentId, error) = await VerifyAsync(ct);
        if (error != null) return error;
        if (request.Keys is not { Length: <= 100 } keys ||
            keys.Any(key => string.IsNullOrWhiteSpace(key?.WordKey) || string.IsNullOrWhiteSpace(key.MeaningKey)))
            return Invalid();
        var pairs = new JsonArray();
        foreach (var key in keys)
            pairs.Add(new JsonObject { ["wordKey"] = key!.WordKey, ["meaningKey"] = key.MeaningKey });
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Post,
            $"students/{studentId}/notebook/membership", new JsonObject { ["keys"] = pairs }, ct));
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
        var body = await BodyAsync(AddFields, ct);
        if (body == null || !body.ContainsKey("word") || (!body.ContainsKey("meaningId") && !body.ContainsKey("meaning"))) return Invalid();
        body["actor"] = new JsonObject { ["type"] = "student" };
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Post,
            $"students/{studentId}/notebook/items", body, ct));
    }

    /// <summary>Edits a rejected word: word and meaning are required, partOfSpeech is optional.</summary>
    [HttpPost("items/{itemId}/resubmit")]
    public async Task<IActionResult> ResubmitAsync(string itemId, CancellationToken ct)
    {
        var (studentId, error) = await VerifyAsync(ct);
        if (error != null) return error;
        if (!Guid.TryParse(itemId, out var id) || id == Guid.Empty) return Invalid();
        var body = await BodyAsync(ResubmitFields, ct);
        if (body == null || !body.ContainsKey("word") || !body.ContainsKey("meaning")) return Invalid();
        body["actor"] = new JsonObject { ["type"] = "student" };
        return StudentVocabularyProxyService.ToResult(await proxy.SendAsync(HttpMethod.Post,
            $"students/{studentId}/notebook/items/{id}/resubmit", body, ct));
    }

    /// <summary>
    /// Photo import preview (ADR-0027): multipart with exactly one JPEG or PNG <c>file</c> part of at most 20 MB. The
    /// student is verified before the photo is read or forwarded; nothing is added until candidates are confirmed.
    /// </summary>
    [HttpPost("photo")]
    [RequestSizeLimit(StudentVocabularyProxyService.MaxPhotoBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = StudentVocabularyProxyService.MaxPhotoBytes + 1024 * 1024)]
    public async Task<IActionResult> PhotoAsync(CancellationToken ct)
    {
        var (studentId, error) = await VerifyAsync(ct);
        if (error != null) return error;
        var photo = await StudentVocabularyProxyService.ReadPhotoAsync(Request, ct);
        if (photo == null) return Fail(400, "VOCAB_PHOTO_INVALID", "请上传一张 20 MB 以内的 JPG 或 PNG 图片");
        return StudentVocabularyProxyService.ToResult(await proxy.SendPhotoAsync($"students/{studentId}/notebook/photo", photo.Value, ct));
    }

    [HttpPut("photo")]
    [RequestSizeLimit(StudentVocabularyProxyService.MaxPhotoBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = StudentVocabularyProxyService.MaxPhotoBytes + 1024 * 1024)]
    public async Task<IActionResult> StartPhotoAsync(CancellationToken ct, [FromQuery] Guid? importId = null)
    {
        var (studentId, error) = await VerifyAsync(ct);
        if (error != null) return error;
        var photo = await StudentVocabularyProxyService.ReadPhotoAsync(Request, ct);
        if (photo == null) return Fail(400, "VOCAB_PHOTO_INVALID", "请上传一张 20 MB 以内的 JPG 或 PNG 图片");
        return imports.Start(PhotoOwner(studentId!), async (services, token) => StudentVocabularyProxyService.ToResult(
            await services.GetRequiredService<StudentVocabularyProxyService>().SendPhotoAsync($"students/{studentId}/notebook/photo", photo.Value, token)), ct, importId, Request.Form.Files[0].FileName);
    }

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpGet("photo")]
    public async Task<IActionResult> GetPhotoAsync(CancellationToken ct, [FromQuery] Guid? importId = null)
    {
        var (studentId, error) = await VerifyAsync(ct);
        return error ?? imports.Get(PhotoOwner(studentId!), importId);
    }

        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpGet("photo/tasks")]
    public async Task<IActionResult> ListPhotosAsync(CancellationToken ct)
    {
        var (studentId, error) = await VerifyAsync(ct);
        return error ?? imports.List(PhotoOwner(studentId!));
    }

    [HttpDelete("photo/{id:guid}")]
    public async Task<IActionResult> ClosePhotoAsync(Guid id, CancellationToken ct)
    {
        var (studentId, error) = await VerifyAsync(ct);
        return error ?? imports.Close(PhotoOwner(studentId!), id);
    }

    [HttpPost("photo/{id:guid}/confirm")]
    public async Task<IActionResult> ConfirmPhotoAsync(Guid id, [FromBody] VocabularyPhotoImportJobs.Confirmation confirmation, CancellationToken ct)
    {
        var (studentId, error) = await VerifyAsync(ct);
        if (error != null) return error;
        return imports.Confirm(PhotoOwner(studentId!), id, confirmation, async (services, body, token) =>
        {
            body["actor"] = new JsonObject { ["type"] = "student" };
            return StudentVocabularyProxyService.ToResult(await services.GetRequiredService<StudentVocabularyProxyService>()
                .SendAsync(HttpMethod.Post, $"students/{studentId}/notebook/items", body, token));
        }, ct);
    }

    private VocabularyPhotoImportJobs.Owner PhotoOwner(string studentId) => new(StudentAuthorizationService.GetAccountId(User)!, studentId);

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

    private static IActionResult Fail(int status, string code, string message)
        => StudentVocabularyProxyService.ToResult(StudentVocabularyProxyService.Error(status, code, message));
    private static IActionResult Forbidden() => Fail(403, "VOCAB_PLAN_FORBIDDEN", "无权访问该学生的生词本");
    private static IActionResult Invalid() => Fail(400, "VOCAB_INVALID_REQUEST", "请求参数无效");
}
