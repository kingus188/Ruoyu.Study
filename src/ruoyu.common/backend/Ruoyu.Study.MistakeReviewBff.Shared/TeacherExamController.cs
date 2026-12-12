using System.ComponentModel.DataAnnotations;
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
        decimal? Score, decimal? MaxScore, int PageCount);
    private sealed record ExamPage(Paper[] Items, bool HasMore);
    private sealed record Envelope<T>(T Data);

    [HttpGet]
    public Task<IActionResult> ListAsync(Guid student, [Range(1, 100000)] int page = 1, CancellationToken ct = default) =>
        ReadAsync(student, async allowed =>
        {
            if (!TeacherListSubject.TrySelect(allowed, Request.Query["subject"], out var subject)) return Forbid();
            var list = await GetAsync<ExamPage>(student, $"exams?page={page}&subject={subject}", ct);
            if (list.Items == null) throw new JsonException();
            var items = list.Items.Where(p => p.Subject == subject);
            return Ok(new { success = true, data = new { items, list.HasMore, subjects = allowed } });
        }, ct);

    [HttpGet("{id:guid}")]
    public Task<IActionResult> DetailAsync(Guid student, Guid id, CancellationToken ct) =>
        ReadAsync(student, async allowed =>
        {
            var exam = await AuthorizedPaperAsync(student, id, allowed, ct);
            return Ok(new { success = true, data = exam });
        }, ct);

    [HttpGet("{id:guid}/pages/{position:int}")]
    public Task<IActionResult> PageAsync(Guid student, Guid id, int position, string? size, CancellationToken ct) =>
        ReadAsync(student, async allowed =>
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

    private async Task<IActionResult> ReadAsync(Guid student, Func<int[], Task<IActionResult>> read, CancellationToken ct)
    {
        try
        {
            var allowed = subjects.GetSubjectIds(User).Where(id => id is >= 1 and <= 9).Distinct().Order().ToArray();
            if (allowed.Length == 0 || !(await ExtractionReviewScope.LinkedStudentsAsync(User, students, ct)).Contains(student.ToString("D")))
                return Forbid();
            return await read(allowed);
        }
        catch (EmendaResourceException e) { return StatusCode(e.StatusCode, new { success = false, errorCode = e.ErrorCode }); }
        catch (EmendaFailureException e) { return StatusCode(e.StatusCode, new { success = false, errorCode = e.ErrorCode }); }
        catch (JsonException) { return StatusCode(502, new { success = false, errorCode = "EMENDA_INVALID_RESPONSE" }); }
    }
}
