using System.ComponentModel.DataAnnotations;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Emenda;

namespace Ruoyu.Study.MistakeReviewBff.Shared;

[ApiController, Authorize, Route("api/students/{student:guid}/exams")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TeacherExamController(
    ISubjectResolver subjects, IStudentHttpClient students, IEmendaHttpClient emenda) : ControllerBase
{
    // Deliberately omit extraction job identifiers, counts and unassigned subjects.
    private sealed record Paper(Guid Id, int? Subject, string? Title, DateOnly? ExamDate,
        decimal? Score, decimal? MaxScore, int PageCount, decimal? ScoreA, decimal? MaxScoreA,
        decimal? ScoreB, decimal? MaxScoreB, Guid? ScoreToken);
    private sealed record ExamPage(Paper[] Items, bool HasMore);
    private sealed record Envelope<T>(T Data);

    [HttpGet]
    public Task<IActionResult> ListAsync(Guid student, [Range(1, 100000)] int page = 1, CancellationToken ct = default) =>
        WithScopeAsync(student, async allowed =>
        {
            if (!TeacherListSubject.TrySelect(allowed, Request.Query["subject"], out var subject)) return Forbid();
            var list = await GetAsync<ExamPage>(student, $"exams?page={page}&subject={subject}", ct);
            if (list.Items == null) throw new JsonException();
            var items = list.Items.Where(p => p.Subject == subject);
            return Ok(new { success = true, data = new { items, list.HasMore, subjects = allowed } });
        }, ct);

    [HttpGet("{id:guid}")]
    public Task<IActionResult> DetailAsync(Guid student, Guid id, CancellationToken ct) =>
        WithScopeAsync(student, async allowed =>
        {
            var exam = await AuthorizedPaperAsync(student, id, allowed, ct);
            return Ok(new { success = true, data = exam });
        }, ct);

    [HttpGet("{id:guid}/pages/{position:int}")]
    public Task<IActionResult> PageAsync(Guid student, Guid id, int position, string? size, CancellationToken ct) =>
        WithScopeAsync(student, async allowed =>
        {
            var display = EmendaImageSize.Normalize(size);
            if (display == null || position < 1) return BadRequest();
            // The image endpoint is student-scoped only. Recheck the current paper on every read.
            var exam = await AuthorizedPaperAsync(student, id, allowed, ct);
            if (position > exam.PageCount) return NotFound();
            var path = $"exams/{id:D}/pages/{position}" + (display == EmendaImageSize.Full ? "" : $"?size={display}");
            var image = await emenda.CollectionAsync(student, HttpMethod.Get, path, null, true, ct);
            return File(image.Bytes, image.ContentType);
        }, ct);

    public sealed record ScoreEdit(decimal? Score, decimal? MaxScore, decimal? ScoreA, decimal? MaxScoreA,
        decimal? ScoreB, decimal? MaxScoreB, Guid ScoreToken);

    [HttpPut("{id:guid}/score"), Consumes("application/json"), RequestSizeLimit(1024)]
    public Task<IActionResult> SaveScoreAsync(Guid student, Guid id, ScoreEdit edit, CancellationToken ct) =>
        WithScopeAsync(student, async allowed =>
        {
            var paper = await AuthorizedPaperAsync(student, id, allowed, ct);
            if (edit.ScoreToken == Guid.Empty || paper.ScoreToken != edit.ScoreToken) return Conflict();
            using var body = JsonContent.Create(edit);
            var result = await emenda.CollectionAsync(student, HttpMethod.Put,
                $"exams/{id:D}/score?subject={paper.Subject}", body, false, ct);
            return File(result.Bytes, "application/json");
        }, ct);

    public sealed record AnnotationEdit(Guid? BaseEditToken, JsonElement Document);

    [HttpGet("{id:guid}/annotations/summary")]
    public Task<IActionResult> SummaryAsync(Guid student, Guid id, CancellationToken ct) =>
        WithScopeAsync(student, async allowed =>
        {
            var paper = await AuthorizedPaperAsync(student, id, allowed, ct);
            var result = await emenda.CollectionAsync(student, HttpMethod.Get,
                $"exams/{id:D}/annotations/summary?subject={paper.Subject}", null, false, ct);
            return File(result.Bytes, "application/json");
        }, ct);

    [HttpGet("{id:guid}/pages/{position:int}/annotation")]
    public Task<IActionResult> AnnotationAsync(Guid student, Guid id, int position, CancellationToken ct) =>
        WithScopeAsync(student, async allowed =>
        {
            var paper = await AuthorizedPaperAsync(student, id, allowed, ct);
            if (position < 1 || position > paper.PageCount) return NotFound();
            var result = await emenda.CollectionAsync(student, HttpMethod.Get,
                $"exams/{id:D}/pages/{position}/annotation?subject={paper.Subject}", null, false, ct);
            return File(result.Bytes, "application/json");
        }, ct);

    [HttpPut("{id:guid}/pages/{position:int}/annotation"), Consumes("application/json"), RequestSizeLimit(2 * 1024 * 1024)]
    public Task<IActionResult> SaveAnnotationAsync(Guid student, Guid id, int position, AnnotationEdit edit, CancellationToken ct) =>
        WithScopeAsync(student, async allowed =>
        {
            var account = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
            if (!Guid.TryParse(account, out var teacherId) || teacherId == Guid.Empty) return Forbid();
            var paper = await AuthorizedPaperAsync(student, id, allowed, ct);
            if (position < 1 || position > paper.PageCount) return NotFound();
            if (edit.Document.ValueKind != JsonValueKind.Object) return BadRequest();
            using var body = JsonContent.Create(new { teacherId, paper.Subject, edit.BaseEditToken, edit.Document });
            var result = await emenda.CollectionAsync(student, HttpMethod.Put,
                $"exams/{id:D}/pages/{position}/annotation", body, false, ct);
            return File(result.Bytes, "application/json");
        }, ct);

    private async Task<Paper> AuthorizedPaperAsync(Guid student, Guid id, int[] allowed, CancellationToken ct)
    {
        var paper = await GetAsync<Paper>(student, $"exams/{id:D}", ct);
        if (paper.Id != id || paper.Subject is not int subject || !allowed.Contains(subject))
            throw new EmendaResourceException(404, "EXAM_NOT_FOUND");
        return paper;
    }

    private async Task<T> GetAsync<T>(Guid student, string path, CancellationToken ct) where T : class
    {
        var response = await emenda.CollectionAsync(student, HttpMethod.Get, path, null, false, ct);
        return JsonSerializer.Deserialize<Envelope<T>>(response.Bytes, JsonSerializerOptions.Web)?.Data
            ?? throw new JsonException();
    }

    private async Task<IActionResult> WithScopeAsync(Guid student, Func<int[], Task<IActionResult>> read, CancellationToken ct)
    {
        try
        {
            var allowed = (await subjects.GetSubjectIdsAsync(User, ct)).Where(id => id is >= 1 and <= 9).Distinct().Order().ToArray();
            if (allowed.Length == 0 || !(await ExtractionReviewScope.LinkedStudentsAsync(User, students, ct)).Contains(student.ToString("D")))
                return Forbid();
            return await read(allowed);
        }
        catch (EmendaResourceException e) { return StatusCode(e.StatusCode, new { success = false, errorCode = e.ErrorCode }); }
        catch (EmendaFailureException e) { return StatusCode(e.StatusCode, new { success = false, errorCode = e.ErrorCode }); }
        catch (JsonException) { return StatusCode(502, new { success = false, errorCode = "EMENDA_INVALID_RESPONSE" }); }
    }
}
