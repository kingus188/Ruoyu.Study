using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController, Authorize, Route("api/students/{student:guid}/exams")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ExamArchiveController(StudentAuthorizationService authorization, IEmendaHttpClient emenda, IConfiguration configuration) : ControllerBase
{
    [HttpGet]
    public Task<IActionResult> ListAsync(Guid student, int page = 1, int? subject = null, CancellationToken ct = default) =>
        ForwardAsync(student, HttpMethod.Get, $"exams?page={page}" + (subject.HasValue ? $"&subject={subject}" : ""), ct);

    [HttpGet("{id:guid}")]
    public Task<IActionResult> GetAsync(Guid student, Guid id, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Get, $"exams/{id:D}", ct);

    [HttpGet("{id:guid}/pages/{position:int}")]
    public Task<IActionResult> PageAsync(Guid student, Guid id, int position, string? size, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Get, $"exams/{id:D}/pages/{position}" +
            (size == null ? "" : "?size=" + Uri.EscapeDataString(size)), ct, image: true);

    [HttpGet("{id:guid}/annotations/summary")]
    public Task<IActionResult> SummaryAsync(Guid student, Guid id, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Get, $"exams/{id:D}/annotations/summary", ct);

    [HttpGet("{id:guid}/pages/{position:int}/annotation")]
    public Task<IActionResult> AnnotationAsync(Guid student, Guid id, int position, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Get, $"exams/{id:D}/pages/{position}/annotation", ct);

    private const int MaxPageBytes = 15 * 1024 * 1024;
    private sealed record PagePolicy(int MaxUploadBytes, int MaxInputEdge, int MaxInputPixels, int TargetEdge, int TargetPixels);

    [HttpGet("~/api/students/{student:guid}/worksheet-pages/policy")]
    public Task<IActionResult> PagePolicyAsync(Guid student, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Get, "worksheet-pages/policy", ct);

    [HttpPost("~/api/students/{student:guid}/worksheet-pages/check"), Consumes("application/json"), RequestSizeLimit(8192)]
    public Task<IActionResult> CheckPagesAsync(Guid student, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Post, "worksheet-pages/check", ct);

    [HttpPut("~/api/students/{student:guid}/worksheet-pages"), Consumes("image/jpeg", "image/png"), RequestSizeLimit(MaxPageBytes)]
    public Task<IActionResult> UploadPageAsync(Guid student, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Put, "worksheet-pages", ct);

    [HttpPut("{id:guid}"), Consumes("application/json"), RequestSizeLimit(16384)]
    public Task<IActionResult> SaveAsync(Guid student, Guid id, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Put, $"exams/{id:D}", ct);

    [HttpPut("{id:guid}/details"), Consumes("application/json"), RequestSizeLimit(2048)]
    public Task<IActionResult> DetailsAsync(Guid student, Guid id, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Put, $"exams/{id:D}/details", ct);

    [HttpPut("{id:guid}/score"), Consumes("application/json"), RequestSizeLimit(1024)]
    public Task<IActionResult> ScoreAsync(Guid student, Guid id, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Put, $"exams/{id:D}/score", ct);

    [HttpGet("{id:guid}/analysis")]
    public Task<IActionResult> ResultAsync(Guid student, Guid id, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Get, $"exams/{id:D}/analysis", ct);

    private const string Worksheets = "~/api/students/{student:guid}/worksheets";

    [HttpGet(Worksheets)]
    public Task<IActionResult> WorksheetsAsync(Guid student, int page = 1, CancellationToken ct = default) =>
        ForwardAsync(student, HttpMethod.Get, $"worksheets?page={page}", ct);

    [HttpGet(Worksheets + "/{id:guid}")]
    public Task<IActionResult> WorksheetAsync(Guid student, Guid id, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Get, $"worksheets/{id:D}", ct);

    [HttpPut(Worksheets + "/{id:guid}"), Consumes("application/json"), RequestSizeLimit(16384)]
    public Task<IActionResult> SaveWorksheetAsync(Guid student, Guid id, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Put, $"worksheets/{id:D}", ct);

    [HttpGet(Worksheets + "/{id:guid}/pages/{position:int}")]
    public Task<IActionResult> WorksheetPageAsync(Guid student, Guid id, int position, string? size, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Get, $"worksheets/{id:D}/pages/{position}" +
            (size == null ? "" : "?size=" + Uri.EscapeDataString(size)), ct, image: true);

    [HttpGet(Worksheets + "/{id:guid}/analysis")]
    public Task<IActionResult> WorksheetResultAsync(Guid student, Guid id, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Get, $"worksheets/{id:D}/analysis", ct);

    private async Task<IActionResult> ForwardAsync(Guid student, HttpMethod method, string resource, CancellationToken ct, bool image = false)
    {
        if (await authorization.ValidateAsync(User, student.ToString(), ct) == null) return StudentAuthorizationService.StudentForbidden();
        using var body = method == HttpMethod.Put || method == HttpMethod.Post ? new StreamContent(Request.Body) : null;
        if (body != null)
        {
            if (!MediaTypeHeaderValue.TryParse(Request.ContentType, out var type)) return BadRequest();
            body.Headers.ContentType = type;
            body.Headers.ContentLength = Request.ContentLength;
        }
        try
        {
            var result = await emenda.CollectionAsync(student, method, resource, body, image, ct);
            if (resource == "worksheet-pages/policy")
            {
                using var doc = JsonDocument.Parse(result.Bytes);
                var policy = doc.RootElement.TryGetProperty("data", out var data)
                    ? data.Deserialize<PagePolicy>(JsonSerializerOptions.Web) : null;
                if (policy is not { MaxUploadBytes: > 0, TargetPixels: > 0, TargetEdge: > 0 } ||
                    policy.TargetPixels > policy.MaxInputPixels || policy.TargetEdge > policy.MaxInputEdge)
                    return StatusCode(502, new { success = false, errorCode = "EMENDA_INVALID_RESPONSE" });
                var ingressBytes = configuration.GetValue<int?>("WorksheetUpload:IngressMaxBytes") ?? MaxPageBytes;
                if (ingressBytes <= 0) return StatusCode(503, new { success = false, errorCode = "WORKSHEET_POLICY_UNAVAILABLE" });
                var effectiveBytes = Math.Min(Math.Min(MaxPageBytes, ingressBytes), policy.MaxUploadBytes);
                return Ok(new { success = true, data = policy with { MaxUploadBytes = effectiveBytes } });
            }
            Response.StatusCode = result.StatusCode;
            return File(result.Bytes, result.ContentType);
        }
        catch (JsonException) { return StatusCode(502, new { success = false, errorCode = "EMENDA_INVALID_RESPONSE" }); }
        catch (EmendaFailureException e) { return StatusCode(e.StatusCode, new { success = false, errorCode = e.ErrorCode }); }
    }
}
