using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController]
[Route("api/ai-tutor/learning/mistakes")]
public sealed class AiTutorLearningController(AiTutorLearningLeases leases, StudentAuthorizationService students,
    AiTutorMistakeReader reader, AiTutorMistakeWriter writer, AiTutorQuestionPreparer preparer, AiTutorCollectionClient collection, ILogger<AiTutorLearningController> logger) : ControllerBase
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
            return item is null ? NotFound() : Ok(await reader.ImageAsync(item, index, ct));
        });

    [AllowAnonymous]
    [HttpPost]
    public Task<IActionResult> SaveAsync()
        => WithLeaseAsync(async (lease, studentId, ct) =>
        {
            if (!AiTutorJson.IsJson(Request.ContentType, Request.Headers.ContentEncoding.Select(value => value ?? "")))
                return StatusCode(415);
            var bytes = await AiTutorJson.ReadAsync(Request.Body, Request.ContentLength, ct, 6_100_000);
            if (bytes is null) return StatusCode(413);
            using var json = AiTutorJson.Parse(bytes);
            if (json.RootElement.ValueKind != JsonValueKind.Object || json.RootElement.EnumerateObject().Count() != 1
                || AiTutorJson.String(json.RootElement, "image") is not { } image)
                return BadRequest(new { code = "INVALID_MISTAKE_IMAGE" });
            return Ok(await writer.SaveAsync(lease, studentId, image, ct));
        }, write: true);

    [AllowAnonymous]
    [HttpPost("/api/ai-tutor/learning/questions/prepare")]
    public Task<IActionResult> PrepareQuestionsAsync()
        => WithLeaseAsync(async (_, _, ct) =>
        {
            if (!AiTutorJson.IsJson(Request.ContentType, Request.Headers.ContentEncoding.Select(value => value ?? ""))) return StatusCode(415);
            var bytes = await AiTutorJson.ReadAsync(Request.Body, Request.ContentLength, ct, 6_100_000);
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
            var conversation = MistakeSourceKind.IsConversation(item);
            return Ok(new { id = item.Id, type = "mistake", subject = item.Subject,
                subjectName = Ruoyu.Study.Common.Constants.SubjectConstants.GetDisplayName(item.Subject),
                item.CreatedAt, description = item.RootCause,
                // The tutor source view carries text only for conversation mistakes.
                questionText = conversation ? item.Content.Statement : null, studentAnswer = conversation ? item.Content.StudentAnswer : null,
                evidence = conversation ? item.Content.Evidence : null, referenceAnswer = conversation ? item.Content.ReferenceAnswer : null,
                automaticCollection = item.ConversationActive && item.ReviewStatus != Ruoyu.Study.MistakeBff.HttpClients.MistakeReviewStatus.Confirmed,
                // The tutor source view validates exact per-mistake routes without a size suffix; it reads originals.
                imageUrls = item.SourceRegions.Select(region => ConversationMistakeImages.Url(item, region.SourceImagePath, "full")).ToArray() });
        }, ct);
    }

    [AllowAnonymous]
    [HttpPost("{id:guid}/analysis")]
    public Task<IActionResult> SaveAnalysisAsync(Guid id)
        => WithLeaseAsync(async (_, studentId, ct) =>
        {
            if (!AiTutorJson.IsJson(Request.ContentType, Request.Headers.ContentEncoding.Select(value => value ?? ""))) return StatusCode(415);
            var bytes = await AiTutorJson.ReadAsync(Request.Body, Request.ContentLength, ct, 64 * 1024);
            if (bytes is null) return StatusCode(413);
            using var json = AiTutorJson.Parse(bytes);
            if (json.RootElement.ValueKind != JsonValueKind.Object) return BadRequest();
            if (await reader.FindAsync(studentId, id, ct) is null) return NotFound();
            return Ok(await collection.SaveAnalysisAsync(HttpContext, studentId, id, json.RootElement, ct));
        }, write: true);

    private async Task<IActionResult> WithLeaseAsync(Func<AiTutorLearningLeases.Lease, string, CancellationToken, Task<IActionResult>> action, bool write = false)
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
            var previousUser = HttpContext.User;
            HttpContext.User = lease.User;
            try { return await action(lease, student.Id, ct); }
            finally { HttpContext.User = previousUser; }
        }, ct, write);
    }

    private async Task<IActionResult> SafelyAsync(Func<Task<IActionResult>> action, CancellationToken ct, bool write = false)
    {
        try
        {
            var result = await action();
            ct.ThrowIfCancellationRequested();
            return result;
        }
        catch (AiTutorCollectionException error) { return StatusCode(error.StatusCode, new { code = error.Code }); }
        catch (ArgumentException) { return BadRequest(new { code = "INVALID_MISTAKE_QUERY" }); }
        catch (JsonException) { return BadRequest(new { code = "INVALID_MISTAKE_IMAGE" }); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            HttpContext.RequestAborted.ThrowIfCancellationRequested();
            return StatusCode(504, new { code = write ? "MISTAKE_WRITE_OUTCOME_UNKNOWN" : "MISTAKE_READ_TIMEOUT" });
        }
        catch (Exception error)
        {
            logger.LogWarning("AI Tutor mistake operation failed: {Category}", error is MistakeFailureException ? "mistake" : "source");
            return StatusCode(502, new { code = write ? "MISTAKE_WRITE_OUTCOME_UNKNOWN" : "MISTAKE_READ_UNAVAILABLE" });
        }
    }

    private static DateOnly ParseDate(string? value, DateOnly fallback)
        => value is null ? fallback : DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date : throw new ArgumentException("Invalid learning date.");
}
