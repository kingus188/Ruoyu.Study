using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Services;
using WebApi.Services;

namespace WebApi.Controllers;

/// <summary>
/// User Portal BFF proxy for periodic Homework student endpoints.
/// The BFF is the authorization boundary and does not forward the user JWT.
/// Calendar requests authorize query studentId values, while daily submissions authorize body values.
///
/// Request bodies are rebuilt as canonical objects with one camelCase property per logical field.
/// Conflicting case variants are rejected with HOMEWORK_INVALID_REQUEST.
/// </summary>
[ApiController]
[Authorize]
[Route("api/student/homework")]
public class StudentHomeworkController : ControllerBase
{
    private readonly HomeworkProxyService _proxy;
    private readonly StudentAuthorizationService _authz;
    private readonly ILogger<StudentHomeworkController> _logger;

    public StudentHomeworkController(
        HomeworkProxyService proxy,
        StudentAuthorizationService authz,
        ILogger<StudentHomeworkController> logger)
    {
        _proxy = proxy;
        _authz = authz;
        _logger = logger;
    }

    // GET /api/student/homework/{id}/calendar: check-in calendar.
    [HttpGet("{id:guid}/calendar")]
    public async Task<IActionResult> GetCalendar(Guid id, [FromQuery] string? studentId, CancellationToken ct)
    {
        var verifiedStudentId = await _authz.ValidateAsync(User, studentId, ct);
        if (verifiedStudentId == null)
            return StudentAuthorizationService.Forbidden("无权访问该学生的打卡日历");

        var path = $"api/student/homework/{id}/calendar?studentId={Uri.EscapeDataString(verifiedStudentId)}";
        var response = await _proxy.ForwardWithPathAsync("GET", path, null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // POST /api/student/homework/{id}/daily-submit: daily check-in.
    [HttpPost("{id:guid}/daily-submit")]
    public async Task<IActionResult> DailySubmit(Guid id, CancellationToken ct)
    {
        var (normalized, requestedStudentId, errorCode) = await NormalizeDailySubmitBodyAsync(ct);
        if (normalized == null || errorCode != null)
        {
            var resolvedErrorCode = errorCode ?? "HOMEWORK_INVALID_REQUEST";
            var message = resolvedErrorCode == "HOMEWORK_INVALID_DATE"
                ? "Date must use yyyy-MM-dd format"
                : "请求体格式无效";
            return BadRequestResult(resolvedErrorCode, message);
        }

        var verifiedStudentId = await _authz.ValidateAsync(User, requestedStudentId, ct);
        if (verifiedStudentId == null)
            return StudentAuthorizationService.Forbidden("无权访问该学生的打卡");

        // Replace the selection with the canonical server-verified student ID.
        normalized["studentId"] = verifiedStudentId;

        var content = HomeworkJsonParser.ToJsonContent(normalized);
        var response = await _proxy.ForwardAsync("POST", $"api/student/homework/{id}/daily-submit", content, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    /// <summary>
    /// Parses a daily submission into a canonical object and extracts studentId for authorization.
    /// </summary>
    private async Task<(JsonObject? normalized, string? studentId, string? errorCode)> NormalizeDailySubmitBodyAsync(
        CancellationToken ct)
    {
        var body = await ReadRawBodyAsync(ct);

        var result = HomeworkJsonParser.Parse(body, new[]
        {
            new HomeworkJsonParser.FieldDefinition("studentId", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("subDate", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("imagePaths", HomeworkJsonParser.FieldType.StringArray),
            new HomeworkJsonParser.FieldDefinition("timezoneOffsetMinutes", HomeworkJsonParser.FieldType.Int),
        });

        if (!result.IsValid || result.Normalized == null)
            return (null, null, "HOMEWORK_INVALID_REQUEST");

        if (result.Normalized["subDate"] is not JsonValue subDateValue
            || !subDateValue.TryGetValue<string>(out var subDateText)
            || !DateOnly.TryParseExact(
                subDateText,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsedSubDate))
        {
            return (null, null, "HOMEWORK_INVALID_DATE");
        }

        result.Normalized["subDate"] =
            parsedSubDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return (result.Normalized, result.StudentId, null);
    }

    /// <summary>
    /// Reads the raw request body and returns null for an empty body.
    /// </summary>
    private async Task<string?> ReadRawBodyAsync(CancellationToken ct)
    {
        Request.EnableBuffering();
        Request.Body.Position = 0;
        using var reader = new StreamReader(Request.Body, Encoding.UTF8, leaveOpen: true);
        var body = await reader.ReadToEndAsync(ct);
        return string.IsNullOrWhiteSpace(body) ? null : body;
    }

    private static IActionResult BadRequestResult(string errorCode, string message)
        => new ObjectResult(new { success = false, errorCode, message }) { StatusCode = 400 };
}
