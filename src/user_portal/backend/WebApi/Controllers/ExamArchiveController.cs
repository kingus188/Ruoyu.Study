using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController, Authorize, Route("api/students/{student:guid}/exams")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ExamArchiveController(StudentAuthorizationService authorization, SharedOriginalsAccess access,
    IHttpClientFactory factory, IEmendaHttpClient emenda) : ControllerBase
{
    private const long UploadLimit = 30L * 15 * 1024 * 1024 + 65536;
    private sealed record Exam(int PageCount, Guid? AnalysisJob);
    private sealed record Envelope(Exam Data);

    [HttpGet]
    public Task<IActionResult> ListAsync(Guid student, int page = 1, int? subject = null, CancellationToken ct = default) =>
        AuthorizedAsync(student, (client, path) => ProxyAsync(client, HttpMethod.Get,
            $"{path}?page={page}" + (subject.HasValue ? $"&subject={subject}" : ""), null, ct), ct);

    [HttpGet("{id:guid}")]
    public Task<IActionResult> GetAsync(Guid student, Guid id, CancellationToken ct) =>
        AuthorizedAsync(student, (client, path) => ProxyAsync(client, HttpMethod.Get, $"{path}/{id:D}", null, ct), ct);

    [HttpGet("{id:guid}/pages/{position:int}")]
    public Task<IActionResult> PageAsync(Guid student, Guid id, int position, CancellationToken ct) =>
        AuthorizedAsync(student, async (client, path) =>
        {
            using var response = await client.GetAsync($"{path}/{id:D}/pages/{position}", HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode) return StatusCode((int)response.StatusCode);
            var mime = response.Content.Headers.ContentType?.MediaType;
            if (mime is not ("image/jpeg" or "image/png")) return StatusCode(502);
            await response.Content.LoadIntoBufferAsync(15 * 1024 * 1024, ct);
            return File(await response.Content.ReadAsByteArrayAsync(ct), mime);
        }, ct);

    [HttpPut("{id:guid}"), ForwardMultipart, RequestSizeLimit(UploadLimit)]
    public Task<IActionResult> SaveAsync(Guid student, Guid id, CancellationToken ct) =>
        AuthorizedAsync(student, (client, path) => ForwardBodyAsync(client, $"{path}/{id:D}", "multipart/form-data", ct), ct);

    [HttpPut("{id:guid}/score"), RequestSizeLimit(1024)]
    public Task<IActionResult> ScoreAsync(Guid student, Guid id, CancellationToken ct) =>
        AuthorizedAsync(student, (client, path) => ForwardBodyAsync(client, $"{path}/{id:D}/score", "application/json", ct), ct);

    [HttpGet("{id:guid}/analysis")]
    public Task<IActionResult> ResultAsync(Guid student, Guid id, CancellationToken ct) =>
        AuthorizedAsync(student, async (client, root) =>
        {
            var path = $"{root}/{id:D}";
            using var lookup = await client.GetAsync(path, ct);
            if (!lookup.IsSuccessStatusCode) return StatusCode((int)lookup.StatusCode);
            var exam = (await lookup.Content.ReadFromJsonAsync<Envelope>(ct))?.Data;
            if (exam?.AnalysisJob is not Guid bound) return NotFound();
            EmendaJob job;
            try { job = await emenda.GetJobAsync(bound, ct); }
            catch (EmendaFailureException e) when (e.StatusCode == 404)
            { return Ok(new { success = true, data = new { status = "Closed" } }); }
            if (job.StudentId != student.ToString() || job.Id != bound) return StatusCode(502);
            job = await emenda.WithResultSummaryAsync(job, ct);
            if (job.Summary is { } counts)
            {
                using var snapshot = await client.PutAsJsonAsync($"{path}/analysis/{bound:D}/result",
                    new { job.Version, counts.Total, counts.Incorrect, counts.Uncertain }, ct);
                if (!snapshot.IsSuccessStatusCode) return StatusCode((int)snapshot.StatusCode);
            }
            return Ok(new { success = true, data = new { job.Status, job.Summary } });
        }, ct);

    [HttpPost("{id:guid}/analysis")]
    public Task<IActionResult> AnalyzeAsync(Guid student, Guid id, CancellationToken ct) =>
        AuthorizedAsync(student, async (client, root) =>
        {
            var path = $"{root}/{id:D}";
            using var lookup = await client.GetAsync(path, ct);
            if (!lookup.IsSuccessStatusCode) return StatusCode((int)lookup.StatusCode);
            var exam = (await lookup.Content.ReadFromJsonAsync<Envelope>(ct))?.Data;
            if (exam is not { PageCount: >= 1 and <= 30 }) return StatusCode(502);
            EmendaJob job;
            if (exam.AnalysisJob is Guid bound)
                job = await emenda.GetJobAsync(bound, ct);
            else
            {
                job = await SubmitPagesAsync(client, path, student, exam.PageCount, ct);
                if (job.StudentId != student.ToString()) return StatusCode(502);
                using var binding = await client.PutAsync($"{path}/analysis/{job.Id:D}", null, ct);
                if (!binding.IsSuccessStatusCode) return StatusCode((int)binding.StatusCode);
            }
            if (job.StudentId != student.ToString()) return StatusCode(502);
            if (job.Status == "AwaitingStart")
            {
                var started = await emenda.StartAsync(job.Id, ct);
                if (started.Id != job.Id || started.StudentId != job.StudentId) return StatusCode(502);
                job = started;
            }
            return Ok(new { success = true, data = new { job.Id, job.Status } });
        }, ct);

    private static async Task<IActionResult> ProxyAsync(HttpClient client, HttpMethod method, string path, HttpContent? content, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path) { Content = content };
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode) return new StatusCodeResult((int)response.StatusCode);
        await response.Content.LoadIntoBufferAsync(128 * 1024, ct);
        return new ContentResult { ContentType = "application/json", Content = await response.Content.ReadAsStringAsync(ct) };
    }

    private Task<IActionResult> ForwardBodyAsync(HttpClient client, string path, string media, CancellationToken ct)
    {
        if (!MediaTypeHeaderValue.TryParse(Request.ContentType, out var header) || header.MediaType != media)
            return Task.FromResult<IActionResult>(BadRequest());
        var body = new StreamContent(Request.Body);
        body.Headers.ContentType = header;
        body.Headers.ContentLength = Request.ContentLength;
        return ProxyAsync(client, HttpMethod.Put, path, body, ct);
    }

    private async Task<EmendaJob> SubmitPagesAsync(HttpClient client, string path, Guid student, int count, CancellationToken ct)
    {
        // Spool one verified page at a time. An entire paper can exceed 400 MiB.
        var files = new List<IFormFile>();
        using var spool = new FileStream(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), FileMode.CreateNew,
            FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        for (var position = 1; position <= count; position++)
        {
            using var page = await client.GetAsync($"{path}/pages/{position}", HttpCompletionOption.ResponseHeadersRead, ct);
            page.EnsureSuccessStatusCode();
            var mime = page.Content.Headers.ContentType?.MediaType;
            if (mime is not ("image/jpeg" or "image/png")) throw new InvalidDataException("Invalid exam page.");
            await page.Content.LoadIntoBufferAsync(15 * 1024 * 1024, ct);
            var start = spool.Position;
            await page.Content.CopyToAsync(spool, ct);
            files.Add(new FormFile(spool, start, spool.Position - start, "images", $"page-{position}")
                { Headers = new HeaderDictionary(), ContentType = mime });
        }
        return await emenda.UploadAsync(student.ToString(), files, ct);
    }

    private async Task<IActionResult> AuthorizedAsync(Guid student, Func<HttpClient, string, Task<IActionResult>> action, CancellationToken ct)
    {
        if (await authorization.ValidateAsync(User, student.ToString(), ct) == null) return StudentAuthorizationService.StudentForbidden();
        if (!access.CanRead) return StatusCode(503);
        using var client = factory.CreateClient(StudentSharedOriginals.ClientName);
        client.Timeout = TimeSpan.FromMinutes(10);
        try { return await action(client, $"api/students/{student:D}/exams"); }
        catch (EmendaFailureException e) { return StatusCode(e.StatusCode, new { success = false, errorCode = e.ErrorCode }); }
        catch (Exception e) when (e is HttpRequestException or IOException || e is OperationCanceledException && !ct.IsCancellationRequested)
        { return StatusCode(503); }
    }
}
