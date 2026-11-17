using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Services;

namespace Ruoyu.Study.MistakeReviewBff.Shared;

[ApiController]
[Route("api/emenda")]
public sealed class EmendaReviewController(IEmendaHttpClient client, EmendaServiceOptions options,
    IStudentInfoFetcher students, ISubjectResolver subjects, IRoleStore staff) : EmendaControllerBase(client, options)
{
    private async Task<string> StaffAsync(CancellationToken ct)
    {
        var account = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(account)) throw new EmendaResourceException(403, "EMENDA_FORBIDDEN");
        try
        {
            if (!await staff.IsRoleByUserIdAsync(account, ct)) throw new EmendaResourceException(403, "EMENDA_FORBIDDEN");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (EmendaResourceException) { throw; }
        catch (Exception) { throw new EmendaResourceException(503, "EMENDA_AUTHORIZATION_UNAVAILABLE"); }
        return account;
    }

    private async Task<string> StudentAsync(string? studentId, CancellationToken ct)
    {
        var account = await StaffAsync(ct);
        if (string.IsNullOrWhiteSpace(studentId)) throw new EmendaResourceException(403, "EMENDA_FORBIDDEN");
        try
        {
            var linked = await students.FetchAsync(account, ct);
            return linked.FirstOrDefault(student => string.Equals(student.Id, studentId, StringComparison.OrdinalIgnoreCase))?.Id
                ?? throw new EmendaResourceException(403, "EMENDA_FORBIDDEN");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (EmendaResourceException) { throw; }
        catch (Exception) { throw new EmendaResourceException(503, "EMENDA_AUTHORIZATION_UNAVAILABLE"); }
    }

    private HashSet<int> Subjects()
    {
        try { return subjects.GetSubjectIds(User).Where(subject => subject is >= 1 and <= 9).ToHashSet(); }
        catch (Exception) { throw new EmendaResourceException(503, "EMENDA_AUTHORIZATION_UNAVAILABLE"); }
    }

    private void RequireSubject(EmendaQuestionView question)
    {
        if (!Subjects().Contains(question.Question.Subject)) throw new EmendaResourceException(403, "EMENDA_SUBJECT_FORBIDDEN");
    }

    private EmendaJob Project(EmendaJob job)
    {
        var allowed = Subjects();
        var questions = job.Questions.Where(view => allowed.Contains(view.Question.Subject)).ToList();
        var sources = questions.SelectMany(view => view.Question.Regions).Select(region => region.SourceId).ToHashSet();
        return job with { Questions = questions, Sources = job.Sources.Where(source => sources.Contains(source.Id)).ToList() };
    }

    [HttpGet("options")]
    public Task<IActionResult> OptionsAsync(CancellationToken ct) => ExecuteOptionsAsync(ct);

    private async Task<IActionResult> ExecuteOptionsAsync(CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            await StaffAsync(ct);
            return Ok(new { success = true, data = new { enabled = EmendaEnabled, canUpload = false, canReview = EmendaEnabled && Subjects().Count > 0 } });
        }
        catch (EmendaResourceException error) { return Failure(error.StatusCode, error.ErrorCode); }
    }

    [HttpGet("extractions")]
    public Task<IActionResult> ListAsync([FromQuery] string? studentId, [FromQuery] int page = 1, CancellationToken ct = default) => ExecuteEmendaAsync(async () =>
    {
        var canonical = await StudentAsync(studentId, ct);
        if (page is < 1 or > 100000) return Failure(400, "EMENDA_INVALID_REQUEST");
        var jobs = await EmendaClient.ListJobsAsync(canonical, page, ct);
        if (jobs.Any(job => !string.Equals(job.StudentId, canonical, StringComparison.OrdinalIgnoreCase)))
            throw new EmendaResourceException(502, "EMENDA_INVALID_RESPONSE");
        // Hidden subjects still contribute to upstream pagination, never to visible counts.
        var visible = jobs.Select(Project).Where(job => job.Version == 0 || job.Questions.Count > 0).ToList();
        return Ok(new { success = true, data = visible, hasMore = jobs.Count == 20 });
    }, ct);

    [HttpGet("extractions/{id:guid}")]
    public Task<IActionResult> GetAsync(Guid id, [FromQuery] string? studentId, CancellationToken ct) => ExecuteEmendaAsync(async () =>
        Ok(new { success = true, data = Project(await RequireJobAsync(id, await StudentAsync(studentId, ct), ct)) }), ct);

    [HttpGet("extractions/{id:guid}/versions/{version:int}")]
    public Task<IActionResult> VersionAsync(Guid id, int version, [FromQuery] string? studentId, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        var job = await RequireJobAsync(id, await StudentAsync(studentId, ct), ct);
        var snapshot = await RequireVersionAsync(job, version, ct);
        var allowed = Subjects();
        return Ok(new { success = true, data = snapshot with { Questions = snapshot.Questions.Where(view => allowed.Contains(view.Question.Subject)).ToList() } });
    }, ct);

    [HttpGet("extractions/{id:guid}/questions/{question:guid}/images/{version:int}/{index:int}")]
    public Task<IActionResult> CropAsync(Guid id, Guid question, int version, int index, [FromQuery] string? studentId, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        var job = await RequireJobAsync(id, await StudentAsync(studentId, ct), ct);
        var snapshot = await RequireVersionAsync(job, version, ct);
        var group = RequireQuestion(snapshot.Questions, question);
        RequireSubject(group);
        if (index < 0 || index >= group.Images.Count) return Failure(404, "EMENDA_NOT_FOUND");
        var image = group.Images[index];
        return VerifiedImage(await EmendaClient.ReadCropAsync(id, question, version, index, ct), image.Length, image.Sha256, "image/png");
    }, ct);

    private async Task<MistakeItemDto> ItemAsync(Guid id, Guid question, string? studentId, CancellationToken ct)
    {
        var job = await RequireJobAsync(id, await StudentAsync(studentId, ct), ct);
        RequireSubject(RequireQuestion(job.Questions, question));
        return await RequireMistakeAsync(job, question, ct);
    }

    [HttpGet("extractions/{id:guid}/questions/{question:guid}/mistake")]
    public Task<IActionResult> MistakeAsync(Guid id, Guid question, [FromQuery] string? studentId, CancellationToken ct) => ExecuteEmendaAsync(async () =>
        Ok(new { success = true, data = await ItemAsync(id, question, studentId, ct) }), ct);

    [HttpGet("extractions/{id:guid}/questions/{question:guid}/practices")]
    public Task<IActionResult> PracticesAsync(Guid id, Guid question, [FromQuery] string? studentId, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        var item = await ItemAsync(id, question, studentId, ct);
        var practices = await EmendaClient.GetPracticesAsync(Guid.Parse(item.Id), ct);
        if (practices.Any(practice => practice.MistakeItemId != Guid.Parse(item.Id) || !string.Equals(practice.StudentId, item.StudentId, StringComparison.OrdinalIgnoreCase)))
            throw new EmendaResourceException(502, "EMENDA_INVALID_RESPONSE");
        return Ok(new { success = true, data = practices });
    }, ct);

    [HttpPost("extractions/{id:guid}/questions/{question:guid}/review")]
    public Task<IActionResult> ReviewAsync(Guid id, Guid question, [FromQuery] string? studentId, [FromBody] EmendaReviewRequest body, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        var job = await RequireJobAsync(id, await StudentAsync(studentId, ct), ct);
        RequireSubject(RequireQuestion(job.Questions, question));
        if (body.ExpectedVersion < 1) return Failure(400, "EMENDA_INVALID_REQUEST");
        if (job.Version != body.ExpectedVersion) return Failure(409, "EMENDA_VERSION_CONFLICT");
        var item = await RequireMistakeAsync(job, question, ct);
        if (item.ReviewStatus != MistakeReviewStatus.PendingReview) return Failure(409, "EMENDA_REVIEW_REJECTED");
        var reviewer = await StaffAsync(ct);
        if (body.ReviewStatus is not (2 or 3) || body.RootCause?.Length > 8000 || body.ReturnReason?.Length > 2000 ||
            body.ReviewStatus == 3 && string.IsNullOrWhiteSpace(body.ReturnReason))
            return Failure(400, "EMENDA_INVALID_REQUEST");
        var result = await EmendaClient.ReviewAsync(id, question, body.ExpectedVersion, Guid.Parse(item.Id),
            body.ReviewStatus, reviewer, body.RootCause, body.ReturnReason, ct);
        if (!result.Success) return Failure(409, "EMENDA_REVIEW_REJECTED");
        return Ok(new { success = true, data = result });
    }, ct);
}
