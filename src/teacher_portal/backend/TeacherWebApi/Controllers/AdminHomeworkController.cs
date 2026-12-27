using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Services;
using Ruoyu.Study.MistakeReviewBff.Shared;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Database;
using TeacherWebApi.Services;
using TeacherWebApi.Subjects;
using Ruoyu.Study.MistakeBff.HttpClients;

namespace TeacherWebApi.Controllers;

/// <summary>
/// Teacher Portal BFF proxy for periodic Homework administration endpoints.
/// The BFF is the authorization boundary and does not forward the user JWT.
/// It verifies the Teacher role, managed students, and authorized subjects. Task creator identity
/// is audit data and does not restrict access for teachers managing the same student.
/// teacherId is always injected from authenticated claims.
///
/// CreatePeriodic rebuilds the body as a canonical object. Conflicting case variants are rejected,
/// and client-provided teacherId values never affect the downstream request.
/// </summary>
[ApiController]
[Authorize]
[Route("api/admin/homework")]
public class AdminHomeworkController : ControllerBase
{
    private readonly IStudentHttpClient? _studentClient;
    private readonly HomeworkProxyService _proxy;
    private readonly TeacherDbService _teacherDb;
    private readonly IStudentInfoFetcher _studentInfoFetcher;
    private readonly ISubjectResolver _subjectResolver;
    private readonly ILogger<AdminHomeworkController> _logger;

    public AdminHomeworkController(
        HomeworkProxyService proxy,
        TeacherDbService teacherDb,
        IStudentInfoFetcher studentInfoFetcher,
        ISubjectResolver subjectResolver,
        ILogger<AdminHomeworkController> logger,
        IStudentHttpClient? studentClient = null)
    {
        _proxy = proxy;
        _studentClient = studentClient;
        _teacherDb = teacherDb;
        _studentInfoFetcher = studentInfoFetcher;
        _subjectResolver = subjectResolver;
        _logger = logger;
    }

    // POST /api/admin/homework/periodic: create a periodic task.
    [HttpPost("periodic")]
    public async Task<IActionResult> CreatePeriodic(CancellationToken ct)
    {
        var teacherId = ResolveTeacherIdFromClaims();
        if (teacherId == null)
            return ForbidResult("无法识别教师身份");

        // Verify the Teacher business identity.
        if (!await _teacherDb.IsTeacherByUserIdAsync(teacherId.Value.ToString(), ct))
            return ForbidResult("当前账号不具备教师权限");

        // Parse the raw JSON and reject conflicting case variants.
        var parsed = await ParsePeriodicRequestAsync(ct);
        if (parsed.ErrorCode != null)
        {
            var message = parsed.ErrorCode == "HOMEWORK_INVALID_DATE"
                ? "Date must use yyyy-MM-dd format"
                : "请求体格式无效或存在冲突的重复字段";
            return BadRequestResult(parsed.ErrorCode, message);
        }

        // Verify that the subject is assigned to the current teacher.
        var allowedSubjects = await _subjectResolver.GetSubjectIdsAsync(User, ct);
        if (parsed.Subject < 0 || !allowedSubjects.Contains(parsed.Subject))
            return BadRequestResult("HOMEWORK_SUBJECT_NOT_ASSIGNED", "当前教师未授权该学科");

        // Verify that every selected student is managed by the current teacher.
        var managedStudents = await _studentInfoFetcher.FetchAsync(teacherId.Value.ToString(), ct);
        var managedStudentIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var student in managedStudents)
        {
            if (!string.IsNullOrWhiteSpace(student.Id)
                && !managedStudentIds.ContainsKey(student.Id))
            {
                managedStudentIds.Add(student.Id, student.Id);
            }
        }

        var canonicalStudentIds = new List<string>();
        var seenStudentIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var unauthorizedCount = 0;
        foreach (var requestedStudentId in parsed.StudentIds)
        {
            if (string.IsNullOrWhiteSpace(requestedStudentId))
                continue;

            var lookupStudentId = requestedStudentId.Trim();
            if (!managedStudentIds.TryGetValue(lookupStudentId, out var canonicalStudentId))
            {
                unauthorizedCount++;
                continue;
            }

            if (seenStudentIds.Add(canonicalStudentId))
                canonicalStudentIds.Add(canonicalStudentId);
        }

        if (canonicalStudentIds.Count == 0 && unauthorizedCount == 0)
        {
            return BadRequestResult(
                "HOMEWORK_STUDENT_IDS_REQUIRED",
                "At least one student ID is required");
        }

        if (unauthorizedCount > 0)
        {
            _logger.LogWarning(
                "Periodic task assignment denied because requested students are not managed. UnauthorizedCount={UnauthorizedCount}",
                unauthorizedCount);
            return ForbidResult("无权给未管辖的学生创建任务");
        }

        if (canonicalStudentIds.Count > 1)
        {
            return BadRequestResult(
                "HOMEWORK_SINGLE_STUDENT_REQUIRED",
                "Homework must be assigned to exactly one student");
        }

        // Build a new outbound body from verified values and the claims-derived teacher ID.
        var studentIdsArray = new JsonArray(canonicalStudentIds.Select(id => JsonValue.Create(id)!).ToArray());
        var outbound = new JsonObject
        {
            ["studentIds"] = studentIdsArray,
            ["subject"] = JsonValue.Create(parsed.Subject)!,
            ["title"] = JsonValue.Create(parsed.Title ?? string.Empty)!,
            ["assignmentInstructions"] = JsonValue.Create(parsed.AssignmentInstructions),
            ["periodDays"] = JsonValue.Create(parsed.PeriodDays)!,
            ["startDate"] = JsonValue.Create(parsed.StartDate)!,
            ["teacherId"] = JsonValue.Create(teacherId.Value.ToString())!,
        };

        var homeworkId = Guid.NewGuid();
        outbound["id"] = homeworkId.ToString();
        try
        {
            var attachments = await HomeworkAssignmentAttachments.BuildAsync(parsed.AttachmentInput, null,
                homeworkId, canonicalStudentIds[0], _studentClient, ct,
                paths => HomeworkAssignmentAttachments.RegisterUploadsAsync(_proxy, homeworkId, canonicalStudentIds[0], teacherId.Value, paths, ct));
            if (attachments != null) outbound["attachments"] = attachments;
        }
        catch (ArgumentException ex) { return BadRequestResult(ex.Message, "Assignment attachments are invalid"); }
        var content = HomeworkJsonParser.ToJsonContent(outbound);
        var response = await _proxy.ForwardAsync("POST", "api/admin/homework/periodic", content, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // GET /api/admin/homework/{id}/students-progress: view student progress.
    [HttpGet("{id:guid}/students-progress")]
    public async Task<IActionResult> GetStudentsProgress(
        Guid id, [FromQuery] string? studentId, CancellationToken ct)
    {
        var teacherId = ResolveTeacherIdFromClaims();
        if (teacherId == null)
            return ForbidResult("无法识别教师身份");

        if (!await _teacherDb.IsTeacherByUserIdAsync(teacherId.Value.ToString(), ct))
            return ForbidResult("当前账号不具备教师权限");

        if (string.IsNullOrWhiteSpace(studentId))
            return BadRequestResult("HOMEWORK_STUDENT_IDS_REQUIRED", "请选择学生");

        var canonicalStudentId = await ResolveManagedStudentIdAsync(teacherId.Value, studentId, ct);
        if (canonicalStudentId == null)
            return ForbidResult("无权查看未管辖学生的打卡进度");

        if (await CheckAssignmentAccessAsync(id, canonicalStudentId, ct) is { } failure) return failure;

        var path = $"api/admin/homework/{id}/students-progress"
                   + $"?studentId={Uri.EscapeDataString(canonicalStudentId)}";
        var response = await _proxy.ForwardWithPathAsync("GET", path, null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // GET /api/admin/homework/{id}/student-calendar: view one student's check-in calendar,
    // including the images uploaded on each day.
    [HttpGet("{id:guid}/student-calendar")]
    public async Task<IActionResult> GetStudentCalendar(
        Guid id, [FromQuery] string? studentId, CancellationToken ct)
    {
        var teacherId = ResolveTeacherIdFromClaims();
        if (teacherId == null)
            return ForbidResult("无法识别教师身份");

        if (!await _teacherDb.IsTeacherByUserIdAsync(teacherId.Value.ToString(), ct))
            return ForbidResult("当前账号不具备教师权限");

        if (string.IsNullOrWhiteSpace(studentId))
            return BadRequestResult("HOMEWORK_STUDENT_IDS_REQUIRED", "请选择学生");

        // Verify that the requested student is managed by the current teacher before exposing
        // any of that student's uploaded images.
        var canonicalStudentId = await ResolveManagedStudentIdAsync(teacherId.Value, studentId, ct);
        if (canonicalStudentId == null)
        {
            _logger.LogWarning("Check-in calendar denied because the requested student is not managed by the teacher.");
            return ForbidResult("无权查看未管辖学生的打卡记录");
        }

        if (await CheckAssignmentAccessAsync(id, canonicalStudentId, ct) is { } failure) return failure;

        var path = $"api/admin/homework/{id}/student-calendar"
                   + $"?studentId={Uri.EscapeDataString(canonicalStudentId)}";
        var response = await _proxy.ForwardWithPathAsync("GET", path, null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    private async Task<IActionResult?> CheckAssignmentAccessAsync(Guid id, string studentId, CancellationToken ct)
    {
        JsonObject? assignment;
        try
        {
            using var response = await _proxy.ForwardWithPathAsync("GET", $"api/homework/{id}", null, ct);
            if (response.StatusCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.NotFound)
                return ForbidResult("无权查看此作业");
            if (!response.IsSuccessStatusCode) return StatusCode(StatusCodes.Status502BadGateway);
            var body = await response.Content.ReadFromJsonAsync<JsonObject>(ct);
            assignment = body?["data"] as JsonObject;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or System.Text.Json.JsonException or OperationCanceledException)
        {
            return StatusCode(StatusCodes.Status502BadGateway);
        }
        if (assignment?["subject"] is not JsonValue value || !value.TryGetValue<int>(out var subject)
            || assignment["studentId"] is not JsonValue owner || !owner.TryGetValue<string>(out var ownerId))
            return StatusCode(StatusCodes.Status502BadGateway);
        if (!(await _subjectResolver.GetSubjectIdsAsync(User, ct)).Contains(subject)
            || !string.Equals(ownerId, studentId, StringComparison.OrdinalIgnoreCase))
            return ForbidResult("无权查看此作业");
        return null;
    }

    /// <summary>
    /// Returns the canonical Student service ID when the requested student is managed by the
    /// teacher, or null when the student is unknown or out of the teacher's scope.
    /// Matching is case-insensitive so client casing never changes the authorization outcome.
    /// </summary>
    private async Task<string?> ResolveManagedStudentIdAsync(
        Guid teacherId, string requestedStudentId, CancellationToken ct)
    {
        var lookupStudentId = requestedStudentId.Trim();
        if (lookupStudentId.Length == 0)
            return null;

        var managedStudents = await _studentInfoFetcher.FetchAsync(teacherId.ToString(), ct);
        foreach (var student in managedStudents)
        {
            if (!string.IsNullOrWhiteSpace(student.Id)
                && string.Equals(student.Id, lookupStudentId, StringComparison.OrdinalIgnoreCase))
            {
                return student.Id;
            }
        }

        return null;
    }

    /// <summary>
    /// Resolves teacherId from ClaimTypes.NameIdentifier or "sub".
    /// </summary>
    private Guid? ResolveTeacherIdFromClaims()
    {
        var claimValue = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                         ?? User.FindFirst("sub")?.Value;

        if (Guid.TryParse(claimValue, out var parsed) && parsed != Guid.Empty)
            return parsed;
        return null;
    }

    /// <summary>
    /// Parses a periodic-create body into a canonical DTO and rejects conflicting case variants.
    ///
    /// The shared parser requires a top-level object, validates field types without throwing
    /// conversions, and emits one camelCase property for each logical field.
    /// </summary>
    private async Task<ParsedPeriodicRequest> ParsePeriodicRequestAsync(CancellationToken ct)
    {
        // Normalize case variants and validate each present field before extracting values.
        var result = await HomeworkJsonParser.ParseRequestAsync(Request, new[]
        {
            new HomeworkJsonParser.FieldDefinition("studentIds", HomeworkJsonParser.FieldType.StringArray),
            new HomeworkJsonParser.FieldDefinition("subject", HomeworkJsonParser.FieldType.Int),
            new HomeworkJsonParser.FieldDefinition("title", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("assignmentInstructions", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("periodDays", HomeworkJsonParser.FieldType.Int),
            new HomeworkJsonParser.FieldDefinition("startDate", HomeworkJsonParser.FieldType.String),
            // Ignore the client teacherId value but still reject conflicting variants.
            new HomeworkJsonParser.FieldDefinition("teacherId", HomeworkJsonParser.FieldType.String),
        }.Concat(HomeworkAssignmentAttachments.Fields).ToArray(), ct, extractStudentId: false);

        if (!result.IsValid || result.Normalized == null)
        {
            return new ParsedPeriodicRequest
            {
                ErrorCode = "HOMEWORK_INVALID_REQUEST",
            };
        }

        var normalized = result.Normalized;

        // Extract studentIds from the normalized string array.
        var studentIds = new List<string>();
        if (normalized["studentIds"] is JsonArray studentArr)
        {
            foreach (var item in studentArr)
            {
                if (item is JsonValue jsonValue && jsonValue.TryGetValue<string>(out var studentId))
                {
                    studentIds.Add(studentId);
                }
            }
        }

        // Extract subject (int).
        int subject = 0;
        if (normalized["subject"] is JsonValue subjJv && subjJv.TryGetValue<int>(out var subjVal))
            subject = subjVal;

        // Extract title (string).
        string? title = null;
        if (normalized["title"] is JsonValue titleValue && titleValue.TryGetValue<string>(out var parsedTitle))
            title = parsedTitle;

        string? assignmentInstructions = null;
        if (normalized["assignmentInstructions"] is JsonValue instructionsValue
            && instructionsValue.TryGetValue<string>(out var parsedInstructions))
        {
            assignmentInstructions = parsedInstructions;
        }

        // Extract periodDays (int).
        int periodDays = 0;
        if (normalized["periodDays"] is JsonValue pdJv && pdJv.TryGetValue<int>(out var pdVal))
            periodDays = pdVal;

        // Parse and canonicalize startDate without depending on the server culture.
        if (normalized["startDate"] is not JsonValue startDateValue
            || !startDateValue.TryGetValue<string>(out var startDateText)
            || !DateOnly.TryParseExact(
                startDateText,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsedStartDate))
        {
            return new ParsedPeriodicRequest
            {
                ErrorCode = "HOMEWORK_INVALID_DATE",
            };
        }
        var startDate = parsedStartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        return new ParsedPeriodicRequest
        {
            AttachmentInput = normalized,
            StudentIds = studentIds,
            Subject = subject,
            Title = title,
            AssignmentInstructions = assignmentInstructions,
            PeriodDays = periodDays,
            StartDate = startDate,
        };
    }

    private static IActionResult ForbidResult(string message)
        => new ObjectResult(new { success = false, errorCode = "HOMEWORK_FORBIDDEN", message }) { StatusCode = 403 };

    private static IActionResult BadRequestResult(string errorCode, string message)
        => new ObjectResult(new { success = false, errorCode, message }) { StatusCode = 400 };

    /// <summary>
    /// Result of parsing and normalizing a periodic-create request.
    /// </summary>
    private sealed class ParsedPeriodicRequest
    {
        public JsonObject AttachmentInput { get; set; } = new();
        public string? ErrorCode { get; set; }
        public List<string> StudentIds { get; set; } = new();
        public int Subject { get; set; }
        public string? Title { get; set; }
        public string? AssignmentInstructions { get; set; }
        public int PeriodDays { get; set; }
        public string? StartDate { get; set; }
    }
}
