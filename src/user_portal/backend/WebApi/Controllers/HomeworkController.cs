using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Services;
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
    private readonly ILogger<HomeworkController> _logger;

    public HomeworkController(
        HomeworkProxyService proxy,
        StudentAuthorizationService authz,
        ILogger<HomeworkController> logger)
    {
        _proxy = proxy;
        _authz = authz;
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

        // Replace the selection with the canonical server-verified student ID.
        normalized["studentId"] = verifiedStudentId;

        var content = HomeworkJsonParser.ToJsonContent(normalized);
        var response = await _proxy.ForwardAsync("POST", $"api/homework/{id}/submit", content, ct);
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
            new HomeworkJsonParser.FieldDefinition("imagePaths", HomeworkJsonParser.FieldType.StringArray),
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
