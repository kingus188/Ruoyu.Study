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

    protected override Task<string> RevisionStudentAsync(string? requested, CancellationToken ct) => StudentAsync(requested, ct);
    protected override bool CanEditSubject(int subject) => Subjects().Contains(subject);

    protected override bool HasRevisionAccess(EmendaJob job)
    {
        var allowed = Subjects();
        return allowed.Count > 0 && (job.Questions.Count == 0 || job.Questions.Any(q => allowed.Contains(q.Question.Subject)));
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
        return job with { Questions = questions, Sources = RevisionsEnabled && allowed.Count > 0 && (questions.Count > 0 || job.Questions.Count == 0) ? job.Sources : job.Sources.Where(source => sources.Contains(source.Id)).ToList() };
    }

    [HttpGet("options")]
    public Task<IActionResult> OptionsAsync(CancellationToken ct) => ExecuteOptionsAsync(ct);

    private async Task<IActionResult> ExecuteOptionsAsync(CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            await StaffAsync(ct);
            var assigned = Subjects();
            var canReview = EmendaEnabled && assigned.Count > 0;
            var canEdit = RevisionsEnabled && canReview;
            return Ok(new { success = true, data = new
            {
                enabled = EmendaEnabled, canUpload = false, canReview, canLegacyReanalyze = false,
                canReadOriginals = canEdit, canReviseQuestion = canEdit, canAddQuestion = canEdit,
                canAnalyzeRegion = canEdit && AnalysisEnabled, editableSubjects = assigned
            } });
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
        var visible = jobs.Select(Project).Where(job => job.Version == 0 || job.Questions.Count > 0 || (RevisionsEnabled && Subjects().Count > 0 && job.Sources.Count > 0)).ToList();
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
    [HttpGet("extractions/{id:guid}/questions/{question:guid}/images/{index:int}")]
    public Task<IActionResult> CropAsync(Guid id, Guid question, int? version, int index, [FromQuery] string? studentId, CancellationToken ct, [FromQuery] string? size = null) => ExecuteEmendaAsync(async () =>
    {
        var job = await RequireJobAsync(id, await StudentAsync(studentId, ct), ct);
        var currentVersion = version ?? job.Version;
        var snapshot = await RequireVersionAsync(job, currentVersion, ct);
        var group = RequireQuestion(snapshot.Questions, question);
        RequireSubject(group);
        if (index < 0 || index >= group.Images.Count) return Failure(404, "EMENDA_NOT_FOUND");
        var image = group.Images[index];
        return await SizedImageAsync(size,
            async () => VerifiedImage(await EmendaClient.ReadCropAsync(id, question, currentVersion, index, ct), image.Length, image.Sha256, "image/png"),
            display => EmendaClient.ReadCropVariantAsync(id, question, currentVersion, index, display, ct));
    }, ct);

    [HttpGet("extractions/{id:guid}/sources/{source:guid}")]
    public Task<IActionResult> SourceAsync(Guid id, Guid source, [FromQuery] string? studentId, CancellationToken ct, [FromQuery] string? size = null) => ExecuteEmendaAsync(async () =>
    {
        var job = await RequireJobAsync(id, await StudentAsync(studentId, ct), ct);
        if (!RevisionsEnabled || !HasRevisionAccess(job)) return Failure(403, "EMENDA_FORBIDDEN");
        var image = job.Sources.SingleOrDefault(entry => entry.Id == source);
        if (image == null) return Failure(404, "EMENDA_NOT_FOUND");
        return await SizedImageAsync(size,
            async () => VerifiedImage(await EmendaClient.ReadSourceAsync(id, source, ct), image.Length, image.Sha256, image.ContentType),
            display => EmendaClient.ReadSourceVariantAsync(id, source, display, ct));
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
        return await ReviewBoundQuestionAsync(job, question, await StaffAsync(ct), body, ct);
    }, ct);
}
