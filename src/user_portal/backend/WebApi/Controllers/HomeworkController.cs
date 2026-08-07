using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Services;
using Ruoyu.Study.MistakeBff.HttpClients;
using WebApi.Services;

namespace WebApi.Controllers;

/// <summary>
/// User Portal BFF proxy for normal Homework endpoints.
/// The BFF is the authorization boundary and does not forward the user JWT.
/// Client-provided studentId values are selections, not identity authority; only a
/// server-verified studentId is forwarded.
///
/// Request bodies are parsed into new canonical objects. Conflicting case variants are rejected,
/// and query endpoints replace every studentId variant with one verified value.
/// </summary>
[ApiController]
[Authorize]
[Route("api/homework")]
public class HomeworkController : ControllerBase
{
    private readonly HomeworkProxyService _proxy;
    private readonly StudentAuthorizationService _authz;
    private readonly IStudentHttpClient _studentClient;
    private readonly ILogger<HomeworkController> _logger;

    public HomeworkController(
        HomeworkProxyService proxy,
        StudentAuthorizationService authz,
        IStudentHttpClient studentClient,
        ILogger<HomeworkController> logger)
    {
        _proxy = proxy;
        _authz = authz;
        _studentClient = studentClient;
        _logger = logger;
    }

    // GET /api/homework/{id}: homework details with studentId in the query.
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, [FromQuery] string? studentId, CancellationToken ct)
    {
        var verifiedStudentId = await _authz.ValidateAsync(User, studentId, ct);
        if (verifiedStudentId == null)
            return StudentAuthorizationService.Forbidden("无权访问该学生的作业");

        var path = $"api/homework/{id}{BuildVerifiedQuery(verifiedStudentId)}";
        var response = await _proxy.ForwardWithPathAsync("GET", path, null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // GET /api/homework: list query.
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? studentId,
        CancellationToken ct)
    {
        var verifiedStudentId = await _authz.ValidateAsync(User, studentId, ct);
        if (verifiedStudentId == null)
            return StudentAuthorizationService.Forbidden("无权访问该学生的作业");

        var path = $"api/homework{BuildVerifiedQuery(verifiedStudentId)}";
        var response = await _proxy.ForwardWithPathAsync("GET", path, null, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    // POST /api/homework/{id}/submit: student submission with studentId in the body.
    [HttpPost("{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken ct)
    {
        var (normalized, requestedStudentId) = await NormalizeSubmitBodyAsync(ct);
        if (normalized == null)
            return BadRequestResult("HOMEWORK_INVALID_REQUEST", "请求体格式无效");

        var verifiedStudentId = await _authz.ValidateAsync(User, requestedStudentId, ct);
        if (verifiedStudentId == null)
            return StudentAuthorizationService.Forbidden("无权访问该学生的作业");

        using (var preflight = await _proxy.ForwardWithPathAsync(
                   "GET", $"api/homework/{id}?studentId={Uri.EscapeDataString(verifiedStudentId)}", null, ct))
        {
            if (!preflight.IsSuccessStatusCode)
                return await HomeworkProxyService.ToActionResultAsync(preflight);
        }

        var partIds = normalized["partIds"] is JsonArray partArray
            ? partArray.Select(node => node?.GetValue<string>() ?? string.Empty)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            : new List<string>();
        var comments = normalized["comments"]?.GetValue<string>();
        if (partIds.Count > 9 || (partIds.Count == 0 && string.IsNullOrWhiteSpace(comments)))
            return BadRequestResult("HOMEWORK_INVALID_SUBMISSION", "A submission requires comments or up to 9 images");

        var finalPaths = new List<string>();
        if (partIds.Count > 0)
        {
            var promoted = await _studentClient.PromoteHomeworkImagesAsync(
                verifiedStudentId, id.ToString("D"), partIds, ct);
            if (!promoted.Success)
                return BadRequestResult("HOMEWORK_IMAGE_PROMOTION_FAILED", "Homework images expired; upload them again");
            finalPaths = promoted.ImagePaths;
        }

        var outbound = new JsonObject
        {
            ["studentId"] = verifiedStudentId,
            ["imagePaths"] = new JsonArray(finalPaths.Select(path => JsonValue.Create(path)!).ToArray()),
        };
        if (comments != null) outbound["comments"] = comments;

        var content = HomeworkJsonParser.ToJsonContent(outbound);
        var response = await _proxy.ForwardAsync("POST", $"api/homework/{id}/submit", content, ct);
        if (!response.IsSuccessStatusCode && finalPaths.Count > 0)
            await _studentClient.DeleteHomeworkImagesAsync(
                verifiedStudentId, id.ToString("D"), finalPaths, CancellationToken.None);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    /// <summary>
    /// Parses the submission into a canonical object and extracts studentId for authorization.
    /// </summary>
    private async Task<(JsonObject? normalized, string? studentId)> NormalizeSubmitBodyAsync(CancellationToken ct)
    {
        var body = await ReadRawBodyAsync(ct);

        var result = HomeworkJsonParser.Parse(body, new[]
        {
            new HomeworkJsonParser.FieldDefinition("studentId", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("partIds", HomeworkJsonParser.FieldType.StringArray),
            new HomeworkJsonParser.FieldDefinition("comments", HomeworkJsonParser.FieldType.String),
        });

        return result.IsValid
            ? (result.Normalized, result.StudentId)
            : (null, null);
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

    /// <summary>
    /// Builds a query that preserves other parameters and contains one verified studentId.
    /// </summary>
    private string BuildVerifiedQuery(string verifiedStudentId)
    {
        var incoming = Request.Query;
        var studentIdLower = "studentid";

        var segments = new List<string> { $"studentId={Uri.EscapeDataString(verifiedStudentId)}" };

        foreach (var key in incoming.Keys)
        {
            if (string.Equals(key, studentIdLower, StringComparison.OrdinalIgnoreCase))
                continue; // drop every case variant of studentId; we inject the verified one

            // Preserve other query parameters (subject, status, page, size, and any future ones),
            // including multi-value parameters.
            var values = incoming[key]!;
            foreach (var value in values)
            {
                segments.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(value ?? string.Empty)}");
            }
        }

        return "?" + string.Join("&", segments);
    }

    private static IActionResult BadRequestResult(string errorCode, string message)
        => new ObjectResult(new { success = false, errorCode, message }) { StatusCode = 400 };
}
