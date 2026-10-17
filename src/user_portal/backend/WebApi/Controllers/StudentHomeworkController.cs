using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Services;
using Ruoyu.Study.MistakeBff.HttpClients;
using WebApi.Services;

namespace WebApi.Controllers;

/// <summary>
/// User Portal BFF proxy for periodic Homework student endpoints.
/// The BFF is the authorization boundary and does not forward the user JWT.
/// Calendar requests authorize query studentId values, while daily submissions authorize body values.
///
/// Request bodies are rebuilt as canonical objects with one camelCase property per logical field.
/// Conflicting case variants are rejected with HOMEWORK_INVALID_REQUEST.
///
/// Daily submissions follow ADR-0005: the browser sends staging partIds, Student promotes them to
/// uploads/homework/{homeworkId}/{studentId}/, and only the promoted paths reach Homework.
/// </summary>
[ApiController]
[Authorize]
[Route("api/student/homework")]
public class StudentHomeworkController : ControllerBase
{
    private const int MaxDailyImageCount = 9;
    private const int PartIdLength = 32;
    private const string LegacyStagingPrefix = "uploads/staging/";
    private const string LegacyStagingSuffix = "/upload.jpg";

    private readonly HomeworkProxyService _proxy;
    private readonly StudentAuthorizationService _authz;
    private readonly IStudentHttpClient _studentClient;
    private readonly ILogger<StudentHomeworkController> _logger;

    public StudentHomeworkController(
        HomeworkProxyService proxy,
        StudentAuthorizationService authz,
        IStudentHttpClient studentClient,
        ILogger<StudentHomeworkController> logger)
    {
        _proxy = proxy;
        _authz = authz;
        _studentClient = studentClient;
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

        var (partIds, imageErrorCode) = ResolveDailyPartIds(normalized);
        if (partIds == null)
        {
            var resolvedImageErrorCode = imageErrorCode ?? "HOMEWORK_INVALID_REQUEST";
            var message = resolvedImageErrorCode switch
            {
                "HOMEWORK_INVALID_IMAGE_COUNT" => "A check-in requires 1 to 9 images",
                "HOMEWORK_INVALID_IMAGE_PATH" => "Check-in image reference is invalid",
                _ => "请求体格式无效",
            };
            return BadRequestResult(resolvedImageErrorCode, message);
        }

        var verifiedStudentId = await _authz.ValidateAsync(User, requestedStudentId, ct);
        if (verifiedStudentId == null)
            return StudentAuthorizationService.Forbidden("无权访问该学生的打卡");

        // Confirm the homework exists, is a check-in and belongs to this student before any storage write.
        using (var preflight = await _proxy.ForwardWithPathAsync(
                   "GET",
                   $"api/student/homework/{id}/calendar?studentId={Uri.EscapeDataString(verifiedStudentId)}",
                   null,
                   ct))
        {
            if (!preflight.IsSuccessStatusCode)
                return await HomeworkProxyService.ToActionResultAsync(preflight);
        }

        var homeworkId = id.ToString("D");
        var promoted = await _studentClient.PromoteHomeworkImagesAsync(verifiedStudentId, homeworkId, partIds, ct);
        if (!promoted.Success)
            return BadRequestResult("HOMEWORK_IMAGE_PROMOTION_FAILED", "Homework images expired; upload them again");
        var finalPaths = promoted.ImagePaths;

        // Rebuild the outbound body: the verified student and only Student-returned final paths.
        var outbound = new JsonObject
        {
            ["studentId"] = verifiedStudentId,
            ["subDate"] = normalized["subDate"]!.DeepClone(),
            ["imagePaths"] = new JsonArray(finalPaths.Select(path => JsonValue.Create(path)!).ToArray()),
        };
        if (normalized["timezoneOffsetMinutes"] is { } timezoneOffsetMinutes)
            outbound["timezoneOffsetMinutes"] = timezoneOffsetMinutes.DeepClone();

        var content = HomeworkJsonParser.ToJsonContent(outbound);
        // A thrown exception means the outcome is unknown, so promoted images are kept on purpose.
        var response = await _proxy.ForwardAsync("POST", $"api/student/homework/{id}/daily-submit", content, ct);
        if (!response.IsSuccessStatusCode && finalPaths.Count > 0)
        {
            _logger.LogWarning(
                "Daily check-in rejected by Homework with status {Status}; deleting {Count} promoted images for homework {HomeworkId}",
                (int)response.StatusCode, finalPaths.Count, homeworkId);
            await _studentClient.DeleteHomeworkImagesAsync(
                verifiedStudentId, homeworkId, finalPaths, CancellationToken.None);
        }
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    /// <summary>
    /// Resolves the staging part IDs of a daily submission. New pages send <c>partIds</c>; pages loaded
    /// before the change send <c>imagePaths</c>, which are accepted only as exact staging paths
    /// <c>uploads/staging/{32 hex}/upload.jpg</c> and converted to part IDs.
    /// Returns 1 to 9 distinct lowercase part IDs, or null with an error code.
    /// </summary>
    private static (List<string>? partIds, string? errorCode) ResolveDailyPartIds(JsonObject normalized)
    {
        var partIdNode = normalized["partIds"] as JsonArray;
        var legacyPathNode = normalized["imagePaths"] as JsonArray;
        if (partIdNode != null && legacyPathNode != null)
            return (null, "HOMEWORK_INVALID_REQUEST");

        var candidates = new List<string>();
        if (partIdNode != null)
        {
            foreach (var value in partIdNode.Select(node => node!.GetValue<string>()))
            {
                if (!IsPartId(value))
                    return (null, "HOMEWORK_INVALID_IMAGE_PATH");
                candidates.Add(value);
            }
        }
        else if (legacyPathNode != null)
        {
            foreach (var path in legacyPathNode.Select(node => node!.GetValue<string>()))
            {
                var partId = TryGetLegacyStagingPartId(path);
                if (partId == null)
                    return (null, "HOMEWORK_INVALID_IMAGE_PATH");
                candidates.Add(partId);
            }
        }

        var partIds = candidates
            .Select(value => value.ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (partIds.Count == 0 || partIds.Count > MaxDailyImageCount)
            return (null, "HOMEWORK_INVALID_IMAGE_COUNT");
        return (partIds, null);
    }

    private static string? TryGetLegacyStagingPartId(string path)
    {
        if (path.Length != LegacyStagingPrefix.Length + PartIdLength + LegacyStagingSuffix.Length
            || !path.StartsWith(LegacyStagingPrefix, StringComparison.Ordinal)
            || !path.EndsWith(LegacyStagingSuffix, StringComparison.Ordinal))
            return null;

        var partId = path.Substring(LegacyStagingPrefix.Length, PartIdLength);
        return IsPartId(partId) ? partId : null;
    }

    private static bool IsPartId(string value)
        => value.Length == PartIdLength && value.All(Uri.IsHexDigit);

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
            new HomeworkJsonParser.FieldDefinition("partIds", HomeworkJsonParser.FieldType.StringArray),
            // Legacy field from pages loaded before partIds; only exact staging paths are accepted.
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
