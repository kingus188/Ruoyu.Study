using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController, Authorize, Route("api/students/{student:guid}/exams")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ExamArchiveController(StudentAuthorizationService authorization, IEmendaHttpClient emenda) : ControllerBase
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

    [HttpPut("~/api/students/{student:guid}/worksheet-pages"), Consumes("image/jpeg", "image/png"), RequestSizeLimit(15 * 1024 * 1024)]
    public Task<IActionResult> UploadPageAsync(Guid student, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Put, "worksheet-pages", ct);

    [HttpPut("{id:guid}"), Consumes("application/json"), RequestSizeLimit(8192)]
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

    [HttpPost("{id:guid}/analysis")]
    public Task<IActionResult> AnalyzeAsync(Guid student, Guid id, CancellationToken ct) =>
        ForwardAsync(student, HttpMethod.Post, $"exams/{id:D}/analysis", ct);

    private async Task<IActionResult> ForwardAsync(Guid student, HttpMethod method, string resource, CancellationToken ct, bool image = false)
    {
        if (await authorization.ValidateAsync(User, student.ToString(), ct) == null) return StudentAuthorizationService.StudentForbidden();
        using var body = method == HttpMethod.Put ? new StreamContent(Request.Body) : null;
        if (body != null)
        {
            if (!MediaTypeHeaderValue.TryParse(Request.ContentType, out var type)) return BadRequest();
            body.Headers.ContentType = type;
            body.Headers.ContentLength = Request.ContentLength;
        }
        try
        {
            var result = await emenda.CollectionAsync(student, method, resource, body, image, ct);
            return File(result.Bytes, result.ContentType);
        }
        catch (EmendaFailureException e) { return StatusCode(e.StatusCode, new { success = false, errorCode = e.ErrorCode }); }
    }
}
