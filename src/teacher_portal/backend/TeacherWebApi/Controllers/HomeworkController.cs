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
public partial class HomeworkController : ControllerBase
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
        if (teacherId == null || !await _teacherDb.IsTeacherByUserIdAsync(teacherId.Value.ToString(), ct))
            return Forbidden("当前账号不具备教师权限");

        var parsed = await ParseBodyAsync(ct, new[]
        {
            new HomeworkJsonParser.FieldDefinition("studentId", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("subject", HomeworkJsonParser.FieldType.Int),
            new HomeworkJsonParser.FieldDefinition("worksheetId", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("title", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("deadline", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("assignmentInstructions", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("gradingType", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("maxScore", HomeworkJsonParser.FieldType.Decimal),
            new HomeworkJsonParser.FieldDefinition("comments", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("teacherId", HomeworkJsonParser.FieldType.String),
        }.Concat(HomeworkAssignmentAttachments.Fields).ToArray());
        if (!parsed.IsValid || parsed.Normalized == null)
            return BadRequestResult("HOMEWORK_INVALID_REQUEST", "请求体格式无效或存在冲突字段");

        var studentId = GetString(parsed.Normalized, "studentId");
        var subject = GetInt(parsed.Normalized, "subject");
        if (string.IsNullOrWhiteSpace(studentId))
            return BadRequestResult("HOMEWORK_STUDENT_IDS_REQUIRED", "请选择学生");
        if (!(await _subjectResolver.GetSubjectIdsAsync(User, ct)).Contains(subject))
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
        CopyOptionalString(parsed.Normalized, outbound, "assignmentInstructions");
        CopyOptionalString(parsed.Normalized, outbound, "gradingType");
        CopyOptionalDecimal(parsed.Normalized, outbound, "maxScore");
        CopyOptionalString(parsed.Normalized, outbound, "comments");

        var deadline = GetString(parsed.Normalized, "deadline");
        if (!string.IsNullOrWhiteSpace(deadline))
        {
            if (!DateTimeOffset.TryParse(deadline, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value))
                return BadRequestResult("HOMEWORK_INVALID_DATE", "截止时间格式无效");
            outbound["deadline"] = value.ToString("O", CultureInfo.InvariantCulture);
        }

        var worksheet = GetString(parsed.Normalized, "worksheetId");
        var homeworkId = Guid.NewGuid();
        if (worksheet != null && (!Guid.TryParse(worksheet, out homeworkId) || homeworkId == Guid.Empty))
            return BadRequestResult("WORKSHEET_INVALID", "无效的题单预览");
        outbound["id"] = homeworkId.ToString();
        try
        {
            var published = false;
            if (worksheet != null && parsed.Normalized["assignmentImagePartIds"] is JsonArray { Count: > 0 })
            {
                using var state = await _proxy.ForwardWithPathAsync("GET",
                    $"api/homework/worksheets/{homeworkId}/publication-state?teacherId={teacherId}&studentId={Uri.EscapeDataString(canonicalStudentId)}&subject={subject}", null, ct);
                if (state.StatusCode == System.Net.HttpStatusCode.NotFound)
                    return ExpiredWorksheet();
                if (!state.IsSuccessStatusCode) return await HomeworkProxyService.ToActionResultAsync(state);
                var receipt = await state.Content.ReadFromJsonAsync<JsonObject>(ct);
                if (receipt?["data"]?["published"] is not JsonValue value || !value.TryGetValue(out published))
                    return StatusCode(502);
            }
            var attachments = await HomeworkAssignmentAttachments.BuildAsync(parsed.Normalized, null,
                homeworkId, canonicalStudentId, _studentClient, ct,
                paths => HomeworkAssignmentAttachments.RegisterUploadsAsync(_proxy, homeworkId, canonicalStudentId, teacherId.Value, paths, ct), published);
            if (attachments != null) outbound["attachments"] = attachments;
        }
        catch (ArgumentException ex) { return BadRequestResult(ex.Message, "Assignment attachments are invalid"); }

        using var response = worksheet == null
            ? await _proxy.ForwardAsync("POST", "api/homework", HomeworkJsonParser.ToJsonContent(outbound), ct)
            : await _proxy.ForwardWithPathAsync("POST", $"api/homework/worksheets/{homeworkId}/publish", HomeworkJsonParser.ToJsonContent(outbound), ct);
        if (worksheet != null && response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return ExpiredWorksheet();
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    private ConflictObjectResult ExpiredWorksheet() =>
        Conflict(new { success = false, errorCode = "WORKSHEET_EXPIRED", message = "题单预览已失效，请重新生成。" });

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var teacherId = await ResolveAuthorizedTeacherIdAsync(ct);
        if (teacherId == null) return Forbidden("当前账号不具备教师权限");
        using var response = await _proxy.ForwardWithPathAsync("GET", $"api/homework/{id}", null, ct);
        if (!response.IsSuccessStatusCode)
            return await HomeworkProxyService.ToActionResultAsync(response);

        var body = await response.Content.ReadAsStringAsync(ct);
        var root = JsonNode.Parse(body) as JsonObject;
        var homework = root?["data"] as JsonObject;
        var studentId = homework?["studentId"]?.GetValue<string>();
        if (!await CanAccessSubjectAsync(homework, ct) || string.IsNullOrWhiteSpace(studentId)
            || await ResolveManagedStudentIdAsync(teacherId.Value, studentId, ct) == null)
        {
            return Forbidden("无权查看未管辖学生的作业");
        }

        homework!["canManage"] = true;
        homework["canReview"] = true;
        var isCreator = Guid.TryParse(homework["teacherId"]?.GetValue<string>(), out var creator) && creator == teacherId;
        var editable = homework["homeworkType"]?.GetValue<string>() is "Normal" or "PeriodicCheckIn";
        homework["canEdit"] = isCreator && editable;
        homework["canDelete"] = isCreator && editable && homework["hasSubmissions"]?.GetValue<bool>() == false;
        return Content(root!.ToJsonString(), "application/json");
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var teacherId = await ResolveAuthorizedTeacherIdAsync(ct);
        if (teacherId == null) return Forbidden("当前账号不具备教师权限");

        var requestedStudentId = Request.Query.TryGetValue("studentId", out var studentIdValues)
            ? studentIdValues.FirstOrDefault()
            : null;
        if (string.IsNullOrWhiteSpace(requestedStudentId))
            return BadRequestResult("HOMEWORK_STUDENT_IDS_REQUIRED", "请选择学生");

        var canonicalStudentId = await ResolveManagedStudentIdAsync(
            teacherId.Value, requestedStudentId, ct);
        if (canonicalStudentId == null)
            return Forbidden("无权查看未管辖学生的作业");

        var allowed = await _subjectResolver.GetSubjectIdsAsync(User, ct);
        if (!TeacherListSubject.TrySelect(allowed, Request.Query["subject"], out var subject))
            return Forbidden("当前教师未授权该学科");

        var query = new StringBuilder("api/admin/homework/teacher/tasks?studentId=")
            .Append(Uri.EscapeDataString(canonicalStudentId)).Append("&subject=").Append(subject);
        foreach (var key in new[] { "status", "homeworkType", "page", "size" })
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
        var teacherId = await ResolveAuthorizedTeacherIdAsync(ct);
        if (teacherId == null)
            return Forbidden("当前账号不具备教师权限");
        var homework = await GetManagedHomeworkAsync(id, teacherId.Value, ct);
        if (homework == null) return Forbidden("Cannot access this student's homework");
        if (!IsCreator(homework, teacherId.Value)) return CreatorOnly();
        var parsed = await ParseBodyAsync(ct, new[]
        {
            new HomeworkJsonParser.FieldDefinition("title", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("assignmentInstructions", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("comments", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("deadline", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("startDate", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("periodDays", HomeworkJsonParser.FieldType.Int),
            new HomeworkJsonParser.FieldDefinition("gradingType", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("maxScore", HomeworkJsonParser.FieldType.Decimal),
            new HomeworkJsonParser.FieldDefinition("expectedVersion", HomeworkJsonParser.FieldType.Int),
            new HomeworkJsonParser.FieldDefinition("confirmResetForUpdatedAt", HomeworkJsonParser.FieldType.String),
        }.Concat(HomeworkAssignmentAttachments.Fields).ToArray());
        if (!parsed.IsValid || parsed.Normalized == null)
            return BadRequestResult("HOMEWORK_INVALID_REQUEST", "Invalid assignment update");
        if (parsed.Normalized["expectedVersion"] is JsonValue expected
            && homework["assignmentVersion"] is JsonValue current
            && expected.GetValue<int>() != current.GetValue<int>())
            return new ObjectResult(new { success = false, errorCode = "HOMEWORK_CONFLICT", message = "Homework changed; reload before editing" }) { StatusCode = 409 };
        var outbound = new JsonObject { ["actorId"] = teacherId.Value.ToString() };
        foreach (var field in new[] { "title", "assignmentInstructions", "comments", "startDate", "periodDays", "expectedVersion", "gradingType", "maxScore", "confirmResetForUpdatedAt" })
            if (parsed.Normalized.ContainsKey(field)) outbound[field] = parsed.Normalized[field]?.DeepClone();
        if (parsed.Normalized.ContainsKey("deadline"))
        {
            var deadline = GetString(parsed.Normalized, "deadline");
            if (string.IsNullOrWhiteSpace(deadline)) outbound["clearDeadline"] = true;
            else if (DateTimeOffset.TryParse(deadline, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date))
                outbound["deadline"] = date.ToString("O", CultureInfo.InvariantCulture);
            else return BadRequestResult("HOMEWORK_INVALID_DATE", "Invalid deadline");
        }
        try
        {
            var attachments = await HomeworkAssignmentAttachments.BuildAsync(parsed.Normalized, homework,
                id, homework["studentId"]!.GetValue<string>(), _studentClient, ct,
                paths => HomeworkAssignmentAttachments.RegisterUploadsAsync(_proxy, id, homework["studentId"]!.GetValue<string>(), teacherId.Value, paths, ct));
            if (attachments != null) outbound["attachments"] = attachments;
        }
        catch (ArgumentException ex) { return BadRequestResult(ex.Message, "Assignment attachments are invalid"); }
        var response = await _proxy.ForwardWithPathAsync("PUT", $"api/homework/{id}", HomeworkJsonParser.ToJsonContent(outbound), ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var teacherId = await ResolveAuthorizedTeacherIdAsync(ct);
        if (teacherId == null) return Forbidden("Teacher membership is required");
        var homework = await GetManagedHomeworkAsync(id, teacherId.Value, ct);
        if (homework == null) return Forbidden("Cannot access this student's homework");
        if (!IsCreator(homework, teacherId.Value)) return CreatorOnly();
        var response = await _proxy.ForwardWithPathAsync("DELETE", $"api/homework/{id}?actorId={teacherId:D}", null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    private static bool IsCreator(JsonObject homework, Guid teacherId) =>
        Guid.TryParse(homework["teacherId"]?.GetValue<string>(), out var creator) && creator == teacherId;

    private static IActionResult CreatorOnly() => new ObjectResult(new
    {
        success = false, errorCode = "HOMEWORK_NOT_CREATOR", message = "Only the assignment creator can change or delete it"
    }) { StatusCode = 403 };

    [HttpPost("{id:guid}/review")]
    public async Task<IActionResult> Review(Guid id, CancellationToken ct)
    {
        var teacherId = await ResolveAuthorizedTeacherIdAsync(ct);
        if (teacherId == null)
            return Forbidden("当前账号不具备教师权限");
        if (await GetManagedHomeworkAsync(id, teacherId.Value, ct) == null)
            return Forbidden("无权批阅未管辖学生的作业");

        var parsed = await ParseBodyAsync(ct, new[]
        {
            new HomeworkJsonParser.FieldDefinition("expectedVersion", HomeworkJsonParser.FieldType.Int),
            new HomeworkJsonParser.FieldDefinition("score", HomeworkJsonParser.FieldType.Int),
            new HomeworkJsonParser.FieldDefinition("gradeValue", HomeworkJsonParser.FieldType.Decimal),
            new HomeworkJsonParser.FieldDefinition("reviewComments", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("reviewerId", HomeworkJsonParser.FieldType.String),
        });
        if (!parsed.IsValid || parsed.Normalized == null)
            return BadRequestResult("HOMEWORK_INVALID_REQUEST", "批阅请求格式无效");

        var outbound = new JsonObject
        {
            ["reviewerId"] = teacherId.Value.ToString(),
        };
        CopyOptionalInt(parsed.Normalized, outbound, "expectedVersion");
        CopyOptionalInt(parsed.Normalized, outbound, "score");
        CopyOptionalDecimal(parsed.Normalized, outbound, "gradeValue");
        CopyOptionalString(parsed.Normalized, outbound, "reviewComments");
        var response = await _proxy.ForwardWithPathAsync(
            "POST", $"api/homework/{id}/review", HomeworkJsonParser.ToJsonContent(outbound), ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    [HttpPost("{id:guid}/annotations")]
    [RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> SaveAnnotation(Guid id, CancellationToken ct)
    {
        var teacherId = await ResolveAuthorizedTeacherIdAsync(ct);
        if (teacherId == null) return Forbidden("当前账号不具备教师权限");
        var parsed = await ParseBodyAsync(ct, new[]
        {
            new HomeworkJsonParser.FieldDefinition("sourceImagePath", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("documentJson", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("baseEditToken", HomeworkJsonParser.FieldType.String),
        });
        if (!parsed.IsValid || parsed.Normalized == null)
            return BadRequestResult("HOMEWORK_INVALID_REQUEST", "请求体格式无效或存在冲突字段");

        var sourceImagePath = GetString(parsed.Normalized, "sourceImagePath") ?? string.Empty;
        var documentJson = GetString(parsed.Normalized, "documentJson") ?? string.Empty;
        var baseEditTokenValue = GetString(parsed.Normalized, "baseEditToken");
        if (!string.IsNullOrWhiteSpace(baseEditTokenValue)
            && !Guid.TryParse(baseEditTokenValue, out _))
            return BadRequestResult("HOMEWORK_INVALID_REQUEST", "批注编辑标识无效");

        var managedHomework = await GetManagedHomeworkAsync(id, teacherId.Value, ct);
        if (managedHomework == null) return Forbidden("无权批改未管辖学生的作业");
        var imagePaths = managedHomework["detail"]?["imagePaths"] as JsonArray;
        if (imagePaths == null
            || !imagePaths.Any(node => string.Equals(node?.GetValue<string>(), sourceImagePath, StringComparison.Ordinal)))
            return BadRequestResult("HOMEWORK_INVALID_IMAGE_PATH", "批注原图不属于该作业");

        var outbound = new JsonObject
        {
            ["sourceImagePath"] = sourceImagePath,
            ["documentJson"] = documentJson,
            ["teacherId"] = teacherId.Value.ToString(),
            ["baseEditToken"] = string.IsNullOrWhiteSpace(baseEditTokenValue) ? null : baseEditTokenValue
        };
        var response = await _proxy.ForwardWithPathAsync(
            "POST", $"api/homework/{id}/annotations", HomeworkJsonParser.ToJsonContent(outbound), ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    [HttpGet("{id:guid}/annotation-source")]
    public async Task<IActionResult> GetAnnotationSource(
        Guid id, [FromQuery] string sourceImagePath, CancellationToken ct)
    {
        var teacherId = await ResolveAuthorizedTeacherIdAsync(ct);
        if (teacherId == null) return Forbidden("当前账号不具备教师权限");
        var managedHomework = await GetManagedHomeworkAsync(id, teacherId.Value, ct);
        if (managedHomework == null) return Forbidden("无权批改未管辖学生的作业");
        var imagePaths = managedHomework["detail"]?["imagePaths"] as JsonArray;
        if (imagePaths == null
            || !imagePaths.Any(node => string.Equals(node?.GetValue<string>(), sourceImagePath, StringComparison.Ordinal)))
            return BadRequestResult("HOMEWORK_INVALID_IMAGE_PATH", "批注原图不属于该作业");
        return _studentClient.HomeworkImage(sourceImagePath);
    }

    private async Task<Guid?> ResolveAuthorizedTeacherIdAsync(CancellationToken ct)
    {
        var teacherId = ResolveTeacherId();
        return teacherId.HasValue && await _teacherDb.IsTeacherByUserIdAsync(teacherId.Value.ToString(), ct)
            ? teacherId
            : null;
    }

    private Guid? ResolveTeacherId()
    {
        var value = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                    ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(value, out var id) && id != Guid.Empty ? id : null;
    }

    private async Task<bool> CanAccessSubjectAsync(JsonObject? homework, CancellationToken ct) =>
        homework?["subject"] is JsonValue value && value.TryGetValue<int>(out var subject)
        && (await _subjectResolver.GetSubjectIdsAsync(User, ct)).Contains(subject);

    private async Task<JsonObject?> GetManagedHomeworkAsync(
        Guid homeworkId, Guid teacherId, CancellationToken ct)
    {
        using var response = await _proxy.ForwardWithPathAsync(
            "GET", $"api/homework/{homeworkId}", null, ct);
        if (!response.IsSuccessStatusCode) return null;

        var body = await response.Content.ReadAsStringAsync(ct);
        var root = JsonNode.Parse(body) as JsonObject;
        var homework = root?["data"] as JsonObject;
        var studentId = homework?["studentId"]?.GetValue<string>();
        return await CanAccessSubjectAsync(homework, ct) && !string.IsNullOrWhiteSpace(studentId)
               && await ResolveManagedStudentIdAsync(teacherId, studentId, ct) != null
            ? homework
            : null;
    }

    private async Task<string?> ResolveManagedStudentIdAsync(Guid teacherId, string requested, CancellationToken ct)
    {
        var students = await _studentInfoFetcher.FetchAsync(teacherId.ToString(), ct);
        return students.FirstOrDefault(student =>
            !string.IsNullOrWhiteSpace(student.Id)
            && string.Equals(student.Id, requested.Trim(), StringComparison.OrdinalIgnoreCase))?.Id;
    }

    private Task<HomeworkJsonParser.ParseResult> ParseBodyAsync(
        CancellationToken ct,
        IReadOnlyList<HomeworkJsonParser.FieldDefinition> fields) =>
        HomeworkJsonParser.ParseRequestAsync(Request, fields, ct, extractStudentId: false);

    private static string? GetString(JsonObject value, string name)
        => value[name] is JsonValue item && item.TryGetValue<string>(out var result) ? result : null;

    private static int GetInt(JsonObject value, string name)
        => value[name] is JsonValue item && item.TryGetValue<int>(out var result) ? result : 0;

    private static decimal? GetDecimal(JsonObject value, string name)
        => value[name] is JsonValue item && item.TryGetValue<decimal>(out var result) ? result : null;

    private static void CopyOptionalString(JsonObject source, JsonObject target, string name)
    {
        var value = GetString(source, name);
        if (value != null) target[name] = value;
    }

    private static void CopyOptionalInt(JsonObject source, JsonObject target, string name)
    {
        if (source[name] is JsonValue item && item.TryGetValue<int>(out var value))
            target[name] = value;
    }

    private static void CopyOptionalDecimal(JsonObject source, JsonObject target, string name)
    {
        var value = GetDecimal(source, name);
        if (value.HasValue) target[name] = value.Value;
    }

    private static IActionResult Forbidden(string message)
        => new ObjectResult(new { success = false, errorCode = "HOMEWORK_FORBIDDEN", message }) { StatusCode = 403 };

    private static IActionResult BadRequestResult(string errorCode, string message)
        => new ObjectResult(new { success = false, errorCode, message }) { StatusCode = 400 };
}
