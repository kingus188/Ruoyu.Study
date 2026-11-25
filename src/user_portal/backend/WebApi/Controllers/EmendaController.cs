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
        canReadOriginals = EmendaEnabled, canReviseQuestion = RevisionsEnabled, canDelete = EmendaEnabled,
        canAddQuestion = RevisionsEnabled, canAnalyzeRegion = AnalysisEnabled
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

    [HttpPost("extractions")]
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
        Ok(new { success = true, data = await RequireJobAsync(id, (await StudentAsync(studentId, ct)).Id, ct) }), ct);

    [HttpPost("extractions/{id:guid}/retry")]
    public Task<IActionResult> RetryAsync(Guid id, [FromQuery] string? studentId, [FromBody] EmendaRetryRequest body, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        var student = await StudentAsync(studentId, ct);
        await RequireJobAsync(id, student.Id, ct);
        if (body.RequestKey == Guid.Empty) return Failure(400, "EMENDA_INVALID_REQUEST");
        var job = await EmendaClient.RetryAsync(id, body.RequestKey, ct);
        if (job.Id != id || !string.Equals(job.StudentId, student.Id, StringComparison.OrdinalIgnoreCase))
            throw new EmendaResourceException(502, "EMENDA_INVALID_RESPONSE");
        return Ok(new { success = true, data = job });
    }, ct);

    [HttpGet("extractions/{id:guid}/versions/{version:int}")]
    public Task<IActionResult> VersionAsync(Guid id, int version, [FromQuery] string? studentId, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        var job = await RequireJobAsync(id, (await StudentAsync(studentId, ct)).Id, ct);
        return Ok(new { success = true, data = await RequireVersionAsync(job, version, ct) });
    }, ct);

    [HttpGet("extractions/{id:guid}/sources/{source:guid}")]
    public Task<IActionResult> SourceAsync(Guid id, Guid source, [FromQuery] string? studentId, CancellationToken ct, [FromQuery] string? size = null) => ExecuteEmendaAsync(async () =>
    {
        var job = await RequireJobAsync(id, (await StudentAsync(studentId, ct)).Id, ct);
        var image = job.Sources.SingleOrDefault(image => image.Id == source);
        if (image is null) return Failure(404, "EMENDA_NOT_FOUND");
        return await SizedImageAsync(size,
            async () => VerifiedImage(await EmendaClient.ReadSourceAsync(id, source, ct), image.Length, image.Sha256, image.ContentType),
            display => EmendaClient.ReadSourceVariantAsync(id, source, display, ct));
    }, ct);

    /// <summary>Deletes the student's own upload task with all images; Emenda refuses while a mistake from it is confirmed.</summary>
    [HttpDelete("extractions/{id:guid}")]
    public Task<IActionResult> DeleteAsync(Guid id, [FromQuery] string? studentId, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        var student = await StudentAsync(studentId, ct);
        await RequireJobAsync(id, student.Id, ct);
        var deleted = await EmendaClient.DeleteJobAsync(id, ct);
        if (deleted.Id != id || !string.Equals(deleted.StudentId, student.Id, StringComparison.OrdinalIgnoreCase))
            throw new EmendaResourceException(502, "EMENDA_INVALID_RESPONSE");
        return Ok(new { success = true, data = deleted });
    }, ct);

    [HttpGet("extractions/{id:guid}/questions/{question:guid}/images/{version:int}/{index:int}")]
    [HttpGet("extractions/{id:guid}/questions/{question:guid}/images/{index:int}")]
    public Task<IActionResult> CropAsync(Guid id, Guid question, int? version, int index, [FromQuery] string? studentId, CancellationToken ct, [FromQuery] string? size = null) => ExecuteEmendaAsync(async () =>
    {
        var job = await RequireJobAsync(id, (await StudentAsync(studentId, ct)).Id, ct);
        var currentVersion = version ?? job.Version;
        var snapshot = await RequireVersionAsync(job, currentVersion, ct);
        var group = RequireQuestion(snapshot.Questions, question);
        if (index < 0 || index >= group.Images.Count) return Failure(404, "EMENDA_NOT_FOUND");
        var image = group.Images[index];
        return await SizedImageAsync(size,
            async () => VerifiedImage(await EmendaClient.ReadCropAsync(id, question, currentVersion, index, ct), image.Length, image.Sha256, "image/png"),
            display => EmendaClient.ReadCropVariantAsync(id, question, currentVersion, index, display, ct));
    }, ct);

    [HttpGet("extractions/{id:guid}/questions/{question:guid}/mistake")]
    public Task<IActionResult> MistakeAsync(Guid id, Guid question, [FromQuery] string? studentId, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        var job = await RequireJobAsync(id, (await StudentAsync(studentId, ct)).Id, ct);
        return Ok(new { success = true, data = await RequireMistakeAsync(job, question, ct) });
    }, ct);

    [HttpGet("extractions/{id:guid}/questions/{question:guid}/practices")]
    public Task<IActionResult> PracticesAsync(Guid id, Guid question, [FromQuery] string? studentId, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        var job = await RequireJobAsync(id, (await StudentAsync(studentId, ct)).Id, ct);
        var item = await RequireMistakeAsync(job, question, ct);
        var practices = await EmendaClient.GetPracticesAsync(Guid.Parse(item.Id), ct);
        if (practices.Any(practice => practice.MistakeItemId != Guid.Parse(item.Id) || !string.Equals(practice.StudentId, job.StudentId, StringComparison.OrdinalIgnoreCase)))
            throw new EmendaResourceException(502, "EMENDA_INVALID_RESPONSE");
        return Ok(new { success = true, data = practices });
    }, ct);

    [HttpPost("extractions/{id:guid}/questions/{question:guid}/practices")]
    public Task<IActionResult> PracticeAsync(Guid id, Guid question, [FromQuery] string? studentId, [FromBody] EmendaPracticeRequest body, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        var job = await RequireJobAsync(id, (await StudentAsync(studentId, ct)).Id, ct);
        var item = await RequireMistakeAsync(job, question, ct);
        if (item.ReviewStatus != MistakeReviewStatus.Confirmed) return Failure(409, "EMENDA_REVIEW_REQUIRED");
        if (string.IsNullOrWhiteSpace(body.StudentAnswer) || body.StudentAnswer.Length > 8000 || body.IsCorrect is null || body.Comments?.Length > 2000)
            return Failure(400, "EMENDA_INVALID_REQUEST");
        var practice = await EmendaClient.AddPracticeAsync(Guid.Parse(item.Id), job.StudentId, body.StudentAnswer, body.IsCorrect.Value, body.Comments, ct);
        if (practice.MistakeItemId != Guid.Parse(item.Id) || !string.Equals(practice.StudentId, job.StudentId, StringComparison.OrdinalIgnoreCase))
            throw new EmendaResourceException(502, "EMENDA_INVALID_RESPONSE");
        return Ok(new { success = true, data = practice });
    }, ct);
}
