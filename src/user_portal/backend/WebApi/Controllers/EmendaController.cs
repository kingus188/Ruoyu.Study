using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController]
[Route("api/emenda")]
public sealed class EmendaController(IEmendaHttpClient client, EmendaServiceOptions options,
    StudentAuthorizationService students) : EmendaControllerBase(client, options)
{
    private const long UploadLimit = EmendaHttpClient.MaxUploadImages * 15L * 1024 * 1024 + 65536;

    [HttpGet("options")]
    public IActionResult Options() => Ok(new { success = true, data = new
    {
        enabled = EmendaEnabled, canUpload = UploadsEnabled, canReview = EmendaEnabled,
        canReadReviewBatch = EmendaEnabled, canReadOriginals = EmendaEnabled, canAdjustQuestion = EmendaEnabled,
        canReanalyze = ReanalysisEnabled, canRemoveMistake = EmendaEnabled, canStart = EmendaEnabled
    } });

    private async Task<StudentInfo> StudentAsync(string? requested, CancellationToken ct)
    {
        var student = await students.ResolveAsync(User, requested, ct);
        return student ?? throw new EmendaResourceException(403, "EMENDA_FORBIDDEN");
    }

    protected override async Task<string> RevisionStudentAsync(string? requested, CancellationToken ct) =>
        (await StudentAsync(requested, ct)).Id;

    [HttpPost("extractions/{id:guid}/questions/{question:guid}/review")]
    public Task<IActionResult> ReviewAsync(Guid id, Guid question, [FromQuery] string? studentId, [FromBody] EmendaReviewRequest body, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        if (body.ReviewStatus != 2 || body.ReturnReason != null) return Failure(400, "EMENDA_INVALID_REQUEST");
        var job = await RequireJobAsync(id, await RevisionStudentAsync(studentId, ct), ct);
        var actor = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(actor) || actor.Length > 36) return Failure(403, "EMENDA_FORBIDDEN");
        return await ReviewBoundQuestionAsync(job, question, actor, body, ct);
    }, ct);

    [HttpGet("extractions")]
    public Task<IActionResult> ListAsync([FromQuery] string? studentId, [FromQuery] int page = 1, CancellationToken ct = default) =>
        ExecuteEmendaAsync(async () =>
        {
            var student = await StudentAsync(studentId, ct);
            if (page is < 1 or > 100000) return Failure(400, "EMENDA_INVALID_REQUEST");
            var jobs = await EmendaClient.ListJobsAsync(student.Id, page, ct);
            if (jobs.Any(job => !string.Equals(job.StudentId, student.Id, StringComparison.OrdinalIgnoreCase)))
                throw new EmendaResourceException(502, "EMENDA_INVALID_RESPONSE");
            return Ok(new { success = true, data = jobs, hasMore = jobs.Count == 20 });
        }, ct);

    public sealed record PageSubmission(Guid[] Pages);

    [HttpPost("extractions"), Consumes("application/json"), RequestSizeLimit(8192)]
    public Task<IActionResult> SubmitPagesAsync([FromQuery] string studentId, [FromBody] PageSubmission manifest, CancellationToken ct) =>
        ExecuteEmendaAsync(async () =>
        {
            if (!UploadsEnabled) return Failure(503, "EMENDA_UNAVAILABLE");
            if (Request.Headers.ContainsKey("X-Emenda-Student-Assertion") || manifest.Pages is not { Length: >= 1 and <= EmendaHttpClient.MaxUploadImages }
                || manifest.Pages.Contains(Guid.Empty)) return Failure(400, "EMENDA_INVALID_REQUEST");
            var student = await StudentAsync(studentId, ct);
            var job = await EmendaClient.SubmitPagesAsync(student.Id, manifest.Pages, ct);
            if (job.StudentId != student.Id) throw new EmendaResourceException(502, "EMENDA_INVALID_RESPONSE");
            return StatusCode(202, new { success = true, data = job });
        }, ct);

    [HttpPost("extractions"), Consumes("multipart/form-data")]
    [RequestSizeLimit(UploadLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadLimit)]
    public Task<IActionResult> UploadAsync(CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        if (!UploadsEnabled) return Failure(503, "EMENDA_UNAVAILABLE");
        if (Request.Headers.ContainsKey("X-Emenda-Student-Assertion")) return Failure(400, "EMENDA_INVALID_REQUEST");
        if (!Request.HasFormContentType || Request.ContentType?.StartsWith("multipart/form-data", StringComparison.OrdinalIgnoreCase) != true)
            return Failure(415, "EMENDA_INVALID_REQUEST");
        var form = await Request.ReadFormAsync(ct);
        if (form["studentId"].Count != 1 || form.Keys.Any(key => key != "studentId"))
            return Failure(400, "EMENDA_INVALID_REQUEST");
        var student = await StudentAsync(form["studentId"].ToString(), ct);
        var images = form.Files.ToList();
        if (images.Count is < 1 or > EmendaHttpClient.MaxUploadImages ||
            images.Any(image => image.Name is not ("images" or "images[]") || image.Length is < 1 or > 15 * 1024 * 1024 || image.ContentType is not ("image/jpeg" or "image/png")))
            return Failure(400, "EMENDA_INVALID_REQUEST");
        var job = await EmendaClient.UploadAsync(student.Id, images, ct);
        if (!string.Equals(job.StudentId, student.Id, StringComparison.OrdinalIgnoreCase))
            throw new EmendaResourceException(502, "EMENDA_INVALID_RESPONSE");
        return StatusCode(202, new { success = true, data = job });
    }, ct);

    [HttpGet("extractions/{id:guid}")]
    public Task<IActionResult> GetAsync(Guid id, [FromQuery] string? studentId, CancellationToken ct) => ExecuteEmendaAsync(async () =>
        Ok(new { success = true, data = await EmendaClient.WithResultSummaryAsync(await RequireJobAsync(id, (await StudentAsync(studentId, ct)).Id, ct), ct) }), ct);

    [HttpPost("extractions/{id:guid}/start")]
    public Task<IActionResult> StartAsync(Guid id, [FromQuery] string? studentId, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        var student = await StudentAsync(studentId, ct);
        await RequireJobAsync(id, student.Id, ct, allowProcessing: true);
        var job = await EmendaClient.StartAsync(id, ct);
        if (job.Id != id || !string.Equals(job.StudentId, student.Id, StringComparison.OrdinalIgnoreCase))
            throw new EmendaResourceException(502, "EMENDA_INVALID_RESPONSE");
        return Ok(new { success = true, data = job });
    }, ct);

    [HttpPost("extractions/{id:guid}/retry")]
    public Task<IActionResult> RetryAsync(Guid id, [FromQuery] string? studentId, [FromBody] EmendaRetryRequest body, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        var student = await StudentAsync(studentId, ct);
        await RequireJobAsync(id, student.Id, ct, allowProcessing: true);
        if (body.RequestKey == Guid.Empty) return Failure(400, "EMENDA_INVALID_REQUEST");
        var job = await EmendaClient.RetryAsync(id, body.RequestKey, ct);
        if (job.Id != id || !string.Equals(job.StudentId, student.Id, StringComparison.OrdinalIgnoreCase))
            throw new EmendaResourceException(502, "EMENDA_INVALID_RESPONSE");
        return Ok(new { success = true, data = job });
    }, ct);

    [HttpGet("extractions/{id:guid}/sources/{source:guid}")]
    public Task<IActionResult> SourceAsync(Guid id, Guid source, [FromQuery] string? studentId, CancellationToken ct, [FromQuery] string? size = null) => ExecuteEmendaAsync(async () =>
    {
        var job = await RequireJobAsync(id, (await StudentAsync(studentId, ct)).Id, ct, allowProcessing: size == "thumbnail");
        var image = job.Sources.SingleOrDefault(image => image.Id == source);
        if (image is null) return Failure(404, "EMENDA_NOT_FOUND");
        return await SizedImageAsync(size,
            async () => VerifiedImage(await EmendaClient.ReadSourceAsync(id, source, ct), image.Length, image.Sha256, image.ContentType),
            display => EmendaClient.ReadSourceVariantAsync(id, source, display, ct));
    }, ct);

    [HttpGet("extractions/{id:guid}/questions/{question:guid}/images/{version:int}/{index:int}")]
    [HttpGet("extractions/{id:guid}/questions/{question:guid}/images/{index:int}")]
    public Task<IActionResult> CropAsync(Guid id, Guid question, int? version, int index, [FromQuery] string? studentId, CancellationToken ct, [FromQuery] string? size = null) => ExecuteEmendaAsync(async () =>
    {
        var job = await RequireJobAsync(id, (await StudentAsync(studentId, ct)).Id, ct);
        if (job.Version < 1 || (version.HasValue && version != job.Version)) return Failure(404, "EMENDA_NOT_FOUND");
        var group = RequireQuestion(job.Questions, question);
        if (index < 0 || index >= group.Images.Count) return Failure(404, "EMENDA_NOT_FOUND");
        var image = group.Images[index];
        return await SizedImageAsync(size,
            async () => VerifiedImage(await EmendaClient.ReadCropAsync(id, question, job.Version, index, ct), image.Length, image.Sha256, "image/png"),
            display => EmendaClient.ReadCropVariantAsync(id, question, job.Version, index, display, ct));
    }, ct);

    [HttpGet("extractions/{id:guid}/questions/{question:guid}/mistake")]
    public Task<IActionResult> MistakeAsync(Guid id, Guid question, [FromQuery] string? studentId, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        var job = await RequireJobAsync(id, (await StudentAsync(studentId, ct)).Id, ct);
        return Ok(new { success = true, data = await RequireMistakeAsync(job, question, ct) });
    }, ct);

}
