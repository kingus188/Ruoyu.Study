using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.MistakeBff.HttpClients;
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

    [HttpGet("{id:guid}/report/published")]
    public Task<IActionResult> PublishedAsync(Guid student, Guid id, [Range(1, int.MaxValue)] int? revision, CancellationToken ct) =>
        ReportAsync(student, id, ExamReportAction.Published, revision, ct);

    [HttpGet("{id:guid}/report/history")]
    public Task<IActionResult> HistoryAsync(Guid student, Guid id, CancellationToken ct) =>
        ReportAsync(student, id, ExamReportAction.History, null, ct);

    [HttpGet("{id:guid}/corrections")]
    public Task<IActionResult> CorrectionsAsync(Guid student, Guid id, [FromServices] IMistakeHttpClient mistakes,
        [Range(1, 100000)] int page = 1, CancellationToken ct = default) =>
        WithPaperAsync(student, id, async subject =>
            Ok(await ExamCorrections.ReadAsync(mistakes, student, id, subject, page, ct)), ct);

    private Task<IActionResult> ReportAsync(Guid student, Guid id, ExamReportAction action, int? revision, CancellationToken ct) =>
        WithPaperAsync(student, id, async subject =>
        {
            var result = await emenda.ReportAsync(new(student, id, subject, null, action, revision), ct);
            Response.StatusCode = result.StatusCode;
            return File(result.Bytes, "application/json");
        }, ct);

    [HttpGet("{id:guid}/exports/options")]
    public Task<IActionResult> ExportOptionsAsync(Guid student, Guid id, CancellationToken ct) =>
        ExportAsync(student, id, new(ExamExportCall.Session(User), ExamExportAction.Options), ct);

    [HttpPost("{id:guid}/exports"), Consumes("application/json"), RequestSizeLimit(2048)]
    public Task<IActionResult> StartExportAsync(Guid student, Guid id, ExamExportRequest input, CancellationToken ct) =>
        ExportAsync(student, id, new(ExamExportCall.Session(User), ExamExportAction.Start, Input: input), ct);

    [HttpGet("{id:guid}/exports/{job:guid}")]
    public Task<IActionResult> ExportStatusAsync(Guid student, Guid id, Guid job, CancellationToken ct) =>
        ExportAsync(student, id, new(ExamExportCall.Session(User), ExamExportAction.Status, job), ct);

    [HttpDelete("{id:guid}/exports/{job:guid}")]
    public Task<IActionResult> CancelExportAsync(Guid student, Guid id, Guid job, CancellationToken ct) =>
        ExportAsync(student, id, new(ExamExportCall.Session(User), ExamExportAction.Cancel, job), ct);

    [HttpGet("{id:guid}/exports/{job:guid}/file")]
    public Task<IActionResult> ExportFileAsync(Guid student, Guid id, Guid job, CancellationToken ct) =>
        ExportAsync(student, id, new(ExamExportCall.Session(User), ExamExportAction.File, job), ct);

    private Task<IActionResult> ExportAsync(Guid student, Guid id, ExamExportCall export, CancellationToken ct) =>
        WithPaperAsync(student, id, async subject =>
        {
            if (export.Input?.Mode == "draft") return Forbid();
            var result = await emenda.ReportAsync(new(student, id, subject, null, ExamReportAction.Export, Export: export), ct);
            Response.StatusCode = result.StatusCode;
            if (export.Action != ExamExportAction.File || result.StatusCode != 200) return File(result.Bytes, "application/json");
            return await WithPaperAsync(student, id, current => Task.FromResult<IActionResult>(current == subject
                ? File(result.Bytes, "application/pdf", "exam.pdf") : Forbid()), ct);
        }, ct);

    private sealed record Paper(Guid Id, int? Subject);
    private sealed record PaperResponse(Paper? Data);

    private async Task<IActionResult> WithPaperAsync(Guid student, Guid id, Func<int, Task<IActionResult>> read, CancellationToken ct)
    {
        if (await authorization.ValidateAsync(User, student.ToString("D"), ct) == null)
            return StudentAuthorizationService.StudentForbidden();
        try
        {
            var response = await emenda.CollectionAsync(student, HttpMethod.Get, $"exams/{id:D}", null, false, ct);
            var paper = JsonSerializer.Deserialize<PaperResponse>(response.Bytes, JsonSerializerOptions.Web)?.Data;
            if (paper?.Id != id || paper.Subject is not (>= 1 and <= 9)) return NotFound();
            return await read(paper.Subject.Value);
        }
        catch (MistakeFailureException e) when (e.Kind == "exam_filter_unsupported")
        { return StatusCode(503, new { success = false, errorCode = "EXAM_FILTER_UNSUPPORTED" }); }
        catch (JsonException) { return StatusCode(502, new { success = false, errorCode = "EMENDA_INVALID_RESPONSE" }); }
        catch (EmendaFailureException e) { return StatusCode(e.StatusCode, new { success = false, errorCode = e.ErrorCode }); }
    }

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
