using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController]
[Route("api/ai-tutor/learning/mistakes")]
public sealed class AiTutorLearningController(AiTutorLearningLeases leases, StudentAuthorizationService students,
    AiTutorMistakeReader reader, ILogger<AiTutorLearningController> logger) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public Task<IActionResult> ListAsync(int subject = 0, string? fromDate = null, string? toDate = null, int page = 1)
        => WithLeaseAsync(async (studentId, ct) =>
        {
            var today = AiTutorMistakeReader.Today;
            var from = ParseDate(fromDate, today.AddDays(-6));
            var to = ParseDate(toDate, today);
            return Ok(await reader.ListAsync(studentId, subject, from, to, page, ct));
        });

    [AllowAnonymous]
    [HttpGet("{id:guid}")]
    public Task<IActionResult> DetailAsync(Guid id)
        => WithLeaseAsync(async (studentId, ct) =>
        {
            var item = await reader.FindAsync(studentId, id, ct);
            return item is null ? NotFound() : Ok(AiTutorMistakeReader.Detail(item));
        });

    [AllowAnonymous]
    [HttpGet("{id:guid}/images/{index:int}")]
    public Task<IActionResult> ImageAsync(Guid id, int index)
        => WithLeaseAsync(async (studentId, ct) =>
        {
            var item = await reader.FindAsync(studentId, id, ct);
            return item is null ? NotFound() : Ok(await reader.ImageAsync(item, index, ct));
        });

    [Authorize]
    [HttpGet("/api/ai-tutor/tutoring/mistakes/{id:guid}")]
    public async Task<IActionResult> SourceAsync(Guid id, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var student = await students.ResolveAsync(User, AiTutorStudentContext.RequestedId(HttpContext), ct);
        if (student is null) return StudentAuthorizationService.StudentForbidden();
        return await SafelyAsync(async () =>
        {
            var item = await reader.FindAsync(student.Id, id, ct);
            if (item is null) return NotFound();
            return Ok(new { id = item.Id, type = "mistake", subject = item.Subject,
                subjectName = Ruoyu.Study.Common.Constants.SubjectConstants.GetDisplayName(item.Subject),
                item.CreatedAt, description = item.RootCause,
                imageUrls = item.SourceRegions.Select(region => "/api/image?path=" + Uri.EscapeDataString(region.SourceImagePath) + "&size=medium").Distinct().ToArray() });
        }, ct);
    }

    private async Task<IActionResult> WithLeaseAsync(Func<string, CancellationToken, Task<IActionResult>> action)
    {
        Response.Headers.CacheControl = "no-store";
        if (Request.Headers.ContainsKey("Origin") || Request.Headers.ContainsKey("Sec-Fetch-Site")) return Unauthorized();
        var lease = leases.Find(HttpContext);
        if (lease is null) return Unauthorized();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(HttpContext.RequestAborted, lease.Cancellation);
        budget.CancelAfter(TimeSpan.FromSeconds(15));
        var ct = budget.Token;
        return await SafelyAsync(async () =>
        {
            var student = await students.ResolveAsync(lease.User, lease.StudentId, ct);
            if (student is null) return StudentAuthorizationService.StudentForbidden();
            // The original Bearer remains inside Ruoyu. Reuse Mistake's existing caller pass-through;
            // the Agent sees only an opaque, operation-bound capability and projected learning data.
            var previous = Request.Headers.Authorization;
            Request.Headers.Authorization = lease.Authorization;
            try { return await action(student.Id, ct); }
            finally { Request.Headers.Authorization = previous; }
        }, ct);
    }

    private async Task<IActionResult> SafelyAsync(Func<Task<IActionResult>> action, CancellationToken ct)
    {
        try
        {
            var result = await action();
            ct.ThrowIfCancellationRequested();
            return result;
        }
        catch (ArgumentException) { return BadRequest(new { code = "INVALID_MISTAKE_QUERY" }); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            HttpContext.RequestAborted.ThrowIfCancellationRequested();
            return StatusCode(504, new { code = "MISTAKE_READ_TIMEOUT" });
        }
        catch (Exception error)
        {
            logger.LogWarning("AI Tutor mistake read failed: {Category}", error is MistakeFailureException ? "mistake" : "source");
            return StatusCode(502, new { code = "MISTAKE_READ_UNAVAILABLE" });
        }
    }

    private static DateOnly ParseDate(string? value, DateOnly fallback)
        => value is null ? fallback : DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date : throw new ArgumentException("Invalid learning date.");
}
