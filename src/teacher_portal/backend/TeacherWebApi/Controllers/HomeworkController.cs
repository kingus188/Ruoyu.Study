using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Services;
using Ruoyu.Study.MistakeReviewBff.Shared;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Database;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

/// <summary>
/// Authorized teacher BFF for Normal homework. Every outbound request is rebuilt from verified
/// values; teacher identity is derived from claims and never trusted from the browser.
/// </summary>
[ApiController]
[Authorize]
[Route("api/homework")]
public class HomeworkController : ControllerBase
{
    private readonly HomeworkProxyService _proxy;
    private readonly TeacherDbService _teacherDb;
    private readonly IStudentInfoFetcher _studentInfoFetcher;
    private readonly ISubjectResolver _subjectResolver;
    private readonly IStudentHttpClient _studentClient;

    public HomeworkController(
        HomeworkProxyService proxy,
        TeacherDbService teacherDb,
        IStudentInfoFetcher studentInfoFetcher,
        ISubjectResolver subjectResolver,
        IStudentHttpClient studentClient)
    {
        _proxy = proxy;
        _teacherDb = teacherDb;
        _studentInfoFetcher = studentInfoFetcher;
        _subjectResolver = subjectResolver;
        _studentClient = studentClient;
    }

    [HttpPost]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var teacherId = ResolveTeacherId();
        if (teacherId == null || !_teacherDb.IsTeacherByUserId(teacherId.Value.ToString()))
            return Forbidden("当前账号不具备教师权限");

        var parsed = await ParseBodyAsync(ct, new[]
        {
            new HomeworkJsonParser.FieldDefinition("studentId", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("subject", HomeworkJsonParser.FieldType.Int),
            new HomeworkJsonParser.FieldDefinition("title", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("deadline", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("comments", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("teacherId", HomeworkJsonParser.FieldType.String),
        });
        if (!parsed.IsValid || parsed.Normalized == null)
            return BadRequestResult("HOMEWORK_INVALID_REQUEST", "请求体格式无效或存在冲突字段");

        var studentId = GetString(parsed.Normalized, "studentId");
        var subject = GetInt(parsed.Normalized, "subject");
        if (string.IsNullOrWhiteSpace(studentId))
            return BadRequestResult("HOMEWORK_STUDENT_IDS_REQUIRED", "请选择学生");
        if (!_subjectResolver.GetSubjectIds(User).Contains(subject))
            return BadRequestResult("HOMEWORK_SUBJECT_NOT_ASSIGNED", "当前教师未授权该学科");

        var canonicalStudentId = await ResolveManagedStudentIdAsync(teacherId.Value, studentId, ct);
        if (canonicalStudentId == null)
            return Forbidden("无权给未管辖的学生创建作业");

        var outbound = new JsonObject
        {
            ["studentId"] = canonicalStudentId,
            ["teacherId"] = teacherId.Value.ToString(),
            ["subject"] = subject,
            ["title"] = GetString(parsed.Normalized, "title") ?? string.Empty,
        };
        CopyOptionalString(parsed.Normalized, outbound, "comments");

        var deadline = GetString(parsed.Normalized, "deadline");
        if (!string.IsNullOrWhiteSpace(deadline))
        {
            if (!DateTimeOffset.TryParse(deadline, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value))
                return BadRequestResult("HOMEWORK_INVALID_DATE", "截止时间格式无效");
            outbound["deadline"] = value.ToString("O", CultureInfo.InvariantCulture);
        }

        var response = await _proxy.ForwardAsync(
            "POST", "api/homework", HomeworkJsonParser.ToJsonContent(outbound), ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var teacherId = ResolveAuthorizedTeacherId();
        if (teacherId == null) return Forbidden("当前账号不具备教师权限");
        var response = await _proxy.ForwardWithPathAsync(
            "GET", $"api/homework/{id}?teacherId={teacherId.Value}", null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var teacherId = ResolveAuthorizedTeacherId();
        if (teacherId == null) return Forbidden("当前账号不具备教师权限");

        var query = new StringBuilder($"api/admin/homework/teacher/tasks?teacherId={teacherId.Value}");
        foreach (var key in new[] { "subject", "status", "homeworkType", "page", "size" })
        {
            if (Request.Query.TryGetValue(key, out var value) && value.Count > 0)
                query.Append('&').Append(key).Append('=').Append(Uri.EscapeDataString(value[0]!));
        }

        var response = await _proxy.ForwardWithPathAsync("GET", query.ToString(), null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, CancellationToken ct)
    {
        var teacherId = ResolveAuthorizedTeacherId();
        if (teacherId == null || !await IsOwnedAsync(id, teacherId.Value, ct))
            return Forbidden("该作业不属于当前教师");
        var content = await _proxy.ReadBodyAsContentAsync(ct);
        var response = await _proxy.ForwardAsync("PUT", $"api/homework/{id}", content, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var teacherId = ResolveAuthorizedTeacherId();
        if (teacherId == null || !await IsOwnedAsync(id, teacherId.Value, ct))
            return Forbidden("该作业不属于当前教师");
        var response = await _proxy.ForwardAsync("DELETE", $"api/homework/{id}", null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    [HttpPost("{id:guid}/review")]
    public async Task<IActionResult> Review(Guid id, CancellationToken ct)
    {
        var teacherId = ResolveAuthorizedTeacherId();
        if (teacherId == null || !await IsOwnedAsync(id, teacherId.Value, ct))
            return Forbidden("该作业不属于当前教师");

        var parsed = await ParseBodyAsync(ct, new[]
        {
            new HomeworkJsonParser.FieldDefinition("score", HomeworkJsonParser.FieldType.Int),
            new HomeworkJsonParser.FieldDefinition("reviewComments", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("reviewerId", HomeworkJsonParser.FieldType.String),
        });
        if (!parsed.IsValid || parsed.Normalized == null)
            return BadRequestResult("HOMEWORK_INVALID_REQUEST", "批阅请求格式无效");

        var outbound = new JsonObject
        {
            ["reviewerId"] = teacherId.Value.ToString(),
            ["score"] = GetInt(parsed.Normalized, "score"),
        };
        CopyOptionalString(parsed.Normalized, outbound, "reviewComments");
        var response = await _proxy.ForwardAsync(
            "POST", $"api/homework/{id}/review", HomeworkJsonParser.ToJsonContent(outbound), ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    [HttpGet("{id:guid}/process-history")]
    public async Task<IActionResult> GetHistory(Guid id, CancellationToken ct)
    {
        var teacherId = ResolveAuthorizedTeacherId();
        if (teacherId == null || !await IsOwnedAsync(id, teacherId.Value, ct))
            return Forbidden("该作业不属于当前教师");
        var response = await _proxy.ForwardAsync("GET", $"api/homework/{id}/process-history", null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    [HttpPost("{id:guid}/annotations")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<IActionResult> SaveAnnotation(
        Guid id,
        [FromForm] IFormFile file,
        [FromForm] string sourceImagePath,
        [FromForm] string documentJson,
        [FromForm] int baseRevisionNumber,
        [FromForm] string? changeKind,
        CancellationToken ct)
    {
        var teacherId = ResolveAuthorizedTeacherId();
        if (teacherId == null) return Forbidden("当前账号不具备教师权限");
        if (file == null || file.Length == 0 || file.Length > 15 * 1024 * 1024)
            return BadRequestResult("HOMEWORK_INVALID_ANNOTATION", "批改图片为空或超过15MB");
        if (!string.Equals(file.ContentType, "image/jpeg", StringComparison.OrdinalIgnoreCase))
            return BadRequestResult("HOMEWORK_INVALID_ANNOTATION", "批改图片必须为 JPEG 格式");

        var ownedHomework = await GetOwnedHomeworkAsync(id, teacherId.Value, ct);
        if (ownedHomework == null) return Forbidden("该作业不属于当前教师");
        var studentId = ownedHomework["studentId"]?.GetValue<string>();
        var imagePaths = ownedHomework["detail"]?["imagePaths"] as JsonArray;
        if (string.IsNullOrWhiteSpace(studentId)
            || imagePaths == null
            || !imagePaths.Any(node => string.Equals(node?.GetValue<string>(), sourceImagePath, StringComparison.Ordinal)))
            return BadRequestResult("HOMEWORK_INVALID_IMAGE_PATH", "批注原图不属于该作业");

        byte[] imageData;
        await using (var stream = file.OpenReadStream())
        using (var memory = new MemoryStream())
        {
            await stream.CopyToAsync(memory, ct);
            imageData = memory.ToArray();
        }
        var staged = await _studentClient.StageImageAsync(imageData, "image/jpeg", ct);
        if (!staged.Success)
            return BadRequestResult("HOMEWORK_REVIEW_IMAGE_UPLOAD_FAILED", "批改图片上传失败");
        var parts = staged.StagingPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3)
            return BadRequestResult("HOMEWORK_REVIEW_IMAGE_UPLOAD_FAILED", "批改图片暂存路径无效");

        var revisionId = Guid.NewGuid();
        var promoted = await _studentClient.PromoteHomeworkReviewImageAsync(
            studentId, id.ToString(), revisionId.ToString(), parts[2], ct);
        if (!promoted.Success)
            return BadRequestResult("HOMEWORK_REVIEW_IMAGE_UPLOAD_FAILED", "批改图片转正失败");

        var outbound = new JsonObject
        {
            ["revisionId"] = revisionId.ToString(),
            ["sourceImagePath"] = sourceImagePath,
            ["renderedImagePath"] = promoted.ImagePath,
            ["documentJson"] = documentJson,
            ["teacherId"] = teacherId.Value.ToString(),
            ["baseRevisionNumber"] = baseRevisionNumber,
            ["changeKind"] = string.IsNullOrWhiteSpace(changeKind) ? "save" : changeKind
        };
        var response = await _proxy.ForwardWithPathAsync(
            "POST", $"api/homework/{id}/annotations", HomeworkJsonParser.ToJsonContent(outbound), ct);
        if (!response.IsSuccessStatusCode)
            await _studentClient.DeleteHomeworkReviewImageAsync(studentId, id.ToString(), promoted.ImagePath, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    [HttpGet("{id:guid}/annotations/{annotationId:guid}/revisions/{revisionId:guid}")]
    public async Task<IActionResult> GetAnnotationRevision(
        Guid id, Guid annotationId, Guid revisionId, CancellationToken ct)
    {
        var teacherId = ResolveAuthorizedTeacherId();
        if (teacherId == null || !await IsOwnedAsync(id, teacherId.Value, ct))
            return Forbidden("该作业不属于当前教师");
        var response = await _proxy.ForwardWithPathAsync(
            "GET",
            $"api/homework/{id}/annotations/{annotationId}/revisions/{revisionId}?teacherId={teacherId.Value}",
            null,
            ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    [HttpGet("{id:guid}/annotation-source")]
    public async Task<IActionResult> GetAnnotationSource(
        Guid id, [FromQuery] string sourceImagePath, CancellationToken ct)
    {
        var teacherId = ResolveAuthorizedTeacherId();
        if (teacherId == null) return Forbidden("当前账号不具备教师权限");
        var ownedHomework = await GetOwnedHomeworkAsync(id, teacherId.Value, ct);
        var imagePaths = ownedHomework?["detail"]?["imagePaths"] as JsonArray;
        if (imagePaths == null
            || !imagePaths.Any(node => string.Equals(node?.GetValue<string>(), sourceImagePath, StringComparison.Ordinal)))
            return BadRequestResult("HOMEWORK_INVALID_IMAGE_PATH", "批注原图不属于该作业");
        var content = await _studentClient.DownloadHomeworkImageAsync(sourceImagePath, ct);
        return content.Success ? File(content.Data, content.ContentType) : NotFound();
    }

    [HttpPost("{id:guid}/annotations/{annotationId:guid}/rollback")]
    public async Task<IActionResult> RollbackAnnotation(Guid id, Guid annotationId, CancellationToken ct)
    {
        var teacherId = ResolveAuthorizedTeacherId();
        if (teacherId == null || !await IsOwnedAsync(id, teacherId.Value, ct))
            return Forbidden("该作业不属于当前教师");
        var parsed = await ParseBodyAsync(ct, new[]
        {
            new HomeworkJsonParser.FieldDefinition("targetRevisionId", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("baseRevisionNumber", HomeworkJsonParser.FieldType.Int)
        });
        if (!parsed.IsValid || parsed.Normalized == null
            || !Guid.TryParse(GetString(parsed.Normalized, "targetRevisionId"), out var targetRevisionId))
            return BadRequestResult("HOMEWORK_INVALID_REQUEST", "回退请求格式无效");
        var outbound = new JsonObject
        {
            ["targetRevisionId"] = targetRevisionId.ToString(),
            ["newRevisionId"] = Guid.NewGuid().ToString(),
            ["teacherId"] = teacherId.Value.ToString(),
            ["baseRevisionNumber"] = GetInt(parsed.Normalized, "baseRevisionNumber")
        };
        var response = await _proxy.ForwardWithPathAsync(
            "POST", $"api/homework/{id}/annotations/{annotationId}/rollback",
            HomeworkJsonParser.ToJsonContent(outbound), ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    private Guid? ResolveAuthorizedTeacherId()
    {
        var teacherId = ResolveTeacherId();
        return teacherId.HasValue && _teacherDb.IsTeacherByUserId(teacherId.Value.ToString())
            ? teacherId
            : null;
    }

    private Guid? ResolveTeacherId()
    {
        var value = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                    ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(value, out var id) && id != Guid.Empty ? id : null;
    }

    private async Task<bool> IsOwnedAsync(Guid homeworkId, Guid teacherId, CancellationToken ct)
    {
        using var response = await _proxy.ForwardWithPathAsync(
            "GET", $"api/homework/{homeworkId}?teacherId={teacherId}", null, ct);
        return response.IsSuccessStatusCode;
    }

    private async Task<JsonObject?> GetOwnedHomeworkAsync(Guid homeworkId, Guid teacherId, CancellationToken ct)
    {
        using var response = await _proxy.ForwardWithPathAsync(
            "GET", $"api/homework/{homeworkId}?teacherId={teacherId}", null, ct);
        if (!response.IsSuccessStatusCode) return null;
        var body = await response.Content.ReadAsStringAsync(ct);
        var root = JsonNode.Parse(body) as JsonObject;
        return root?["data"] as JsonObject;
    }

    private async Task<string?> ResolveManagedStudentIdAsync(Guid teacherId, string requested, CancellationToken ct)
    {
        var students = await _studentInfoFetcher.FetchAsync(teacherId.ToString(), ct);
        return students.FirstOrDefault(student =>
            !string.IsNullOrWhiteSpace(student.Id)
            && string.Equals(student.Id, requested.Trim(), StringComparison.OrdinalIgnoreCase))?.Id;
    }

    private async Task<HomeworkJsonParser.ParseResult> ParseBodyAsync(
        CancellationToken ct,
        IReadOnlyList<HomeworkJsonParser.FieldDefinition> fields)
    {
        Request.EnableBuffering();
        Request.Body.Position = 0;
        using var reader = new StreamReader(Request.Body, Encoding.UTF8, leaveOpen: true);
        return HomeworkJsonParser.Parse(await reader.ReadToEndAsync(ct), fields, extractStudentId: false);
    }

    private static string? GetString(JsonObject value, string name)
        => value[name] is JsonValue item && item.TryGetValue<string>(out var result) ? result : null;

    private static int GetInt(JsonObject value, string name)
        => value[name] is JsonValue item && item.TryGetValue<int>(out var result) ? result : 0;

    private static void CopyOptionalString(JsonObject source, JsonObject target, string name)
    {
        var value = GetString(source, name);
        if (value != null) target[name] = value;
    }

    private static IActionResult Forbidden(string message)
        => new ObjectResult(new { success = false, errorCode = "HOMEWORK_FORBIDDEN", message }) { StatusCode = 403 };

    private static IActionResult BadRequestResult(string errorCode, string message)
        => new ObjectResult(new { success = false, errorCode, message }) { StatusCode = 400 };
}
