using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController]
[Route("api/ai-tutor/learning/mistakes")]
public sealed partial class AiTutorLearningController(AiTutorLearningLeases leases, StudentAuthorizationService students,
    AiTutorMistakeReader reader, AiTutorQuestionPreparer preparer, ILogger<AiTutorLearningController> logger) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public Task<IActionResult> ListAsync(int subject = 0, string? fromDate = null, string? toDate = null, int page = 1)
        => WithLeaseAsync(async (_, studentId, ct) =>
        {
            var today = AiTutorMistakeReader.Today;
            var from = ParseDate(fromDate, today.AddDays(-6));
            var to = ParseDate(toDate, today);
            return Ok(await reader.ListAsync(studentId, subject, from, to, page, ct));
        });

    [AllowAnonymous]
    [HttpGet("{id:guid}")]
    public Task<IActionResult> DetailAsync(Guid id)
        => WithLeaseAsync(async (_, studentId, ct) =>
        {
            var item = await reader.FindAsync(studentId, id, ct);
            return item is null ? NotFound() : Ok(AiTutorMistakeReader.Detail(item));
        });

    [AllowAnonymous]
    [HttpGet("{id:guid}/images/{index:int}")]
    public Task<IActionResult> ImageAsync(Guid id, int index)
        => WithLeaseAsync(async (_, studentId, ct) =>
        {
            var item = await reader.FindAsync(studentId, id, ct);
            return item is null ? NotFound() : new JsonResult(await reader.ImageAsync(item, index, ct), OriginalJson);
        });

    [AllowAnonymous]
    [HttpPost("/api/ai-tutor/learning/questions/prepare")]
    public Task<IActionResult> PrepareQuestionsAsync()
        => WithLeaseAsync(async (_, _, ct) =>
        {
            if (!AiTutorJson.IsJson(Request.ContentType, Request.Headers.ContentEncoding.Select(value => value ?? ""))) return StatusCode(415);
            var bytes = await AiTutorJson.ReadAsync(Request.Body, Request.ContentLength, ct, AiTutorJson.ChatImageChars + 16 * 1024);
            if (bytes is null) return StatusCode(413);
            using var json = AiTutorJson.Parse(bytes);
            return Ok(preparer.Prepare(json.RootElement, ct));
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
            var images = MistakeImages.ForDisplay(item);
            return Ok(new { id = item.Id, type = "mistake", subject = item.Subject,
                subjectName = Ruoyu.Study.Common.Constants.SubjectConstants.GetDisplayName(item.Subject),
                item.CreatedAt, description = item.RootCause,
                imageUrls = images.Select(i => i.DisplayUrl), thumbnailUrls = images.Select(i => i.ThumbnailUrl),
                fullscreenUrls = images.Select(i => i.FullscreenUrl), originalUrls = images.Select(i => i.OriginalUrl) });
        }, ct);
    }

    private async Task<IActionResult> WithLeaseAsync(Func<AiTutorLearningLeases.Lease, string, CancellationToken, Task<IActionResult>> action,
        Permission permission = Permission.Learning)
    {
        Response.Headers.CacheControl = "no-store";
        if (Request.Headers.ContainsKey("Origin") || Request.Headers.ContainsKey("Sec-Fetch-Site")) return Unauthorized();
        var lease = leases.Find(HttpContext, original: permission != Permission.Learning);
        if (lease is null) return Unauthorized();
        if (permission switch { Permission.Attach => !lease.CanAttach, Permission.ReadOriginal => !lease.CanReadOriginal,
            _ => lease.Detail }) return StatusCode(403);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(HttpContext.RequestAborted, lease.Cancellation);
        budget.CancelAfter(TimeSpan.FromSeconds(15));
        var ct = budget.Token;
        return await SafelyAsync(async () =>
        {
            var student = await students.ResolveAsync(lease.User, lease.StudentId, ct);
            if (student is null) return StudentAuthorizationService.StudentForbidden();
            var previousUser = HttpContext.User;
            HttpContext.User = lease.User;
            try { return await action(lease, student.Id, ct); }
            finally { HttpContext.User = previousUser; }
        }, ct, permission);
    }

    private async Task<IActionResult> SafelyAsync(Func<Task<IActionResult>> action, CancellationToken ct, Permission permission = Permission.Learning)
    {
        try
        {
            var result = await action();
            ct.ThrowIfCancellationRequested();
            return result;
        }
        catch (HttpRequestException ex) when (permission != Permission.Learning && ex.StatusCode == System.Net.HttpStatusCode.NotFound) { return NotFound(); }
        catch (ArgumentException) { return BadRequest(new { code = "INVALID_MISTAKE_QUERY" }); }
        catch (JsonException) { return BadRequest(new { code = "INVALID_MISTAKE_IMAGE" }); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            HttpContext.RequestAborted.ThrowIfCancellationRequested();
            return StatusCode(504, new { code = permission == Permission.Attach ? "ORIGINAL_ATTACH_OUTCOME_UNKNOWN" : "MISTAKE_READ_TIMEOUT" });
        }
        catch (Exception error)
        {
            logger.LogWarning("AI Tutor mistake operation failed: {Category}", error is MistakeFailureException ? "mistake" : "source");
            return StatusCode(502, new { code = permission == Permission.Attach ? "ORIGINAL_ATTACH_OUTCOME_UNKNOWN" : "MISTAKE_READ_UNAVAILABLE" });
        }
    }

    private static DateOnly ParseDate(string? value, DateOnly fallback)
        => value is null ? fallback : DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date : throw new ArgumentException("Invalid learning date.");
}
