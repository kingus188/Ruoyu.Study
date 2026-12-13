using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract partial class EmendaControllerBase(IEmendaHttpClient client, EmendaServiceOptions options) : ControllerBase
{
    protected IEmendaHttpClient EmendaClient => client;
    protected bool EmendaEnabled => options.Enabled;
    protected bool UploadsEnabled => EmendaEnabled && options.CanUpload;

    protected async Task<IActionResult> ExecuteEmendaAsync(Func<Task<IActionResult>> operation, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        if (!EmendaEnabled) return Failure(503, "EMENDA_UNAVAILABLE");
        if (Request.Query["studentId"].Count > 1) return Failure(400, "EMENDA_INVALID_REQUEST");
        try { return await operation(); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (EmendaResourceException error) { return Failure(error.StatusCode, error.ErrorCode); }
        catch (EmendaFailureException error) { return Failure(error.StatusCode, error.ErrorCode); }
        catch (BadHttpRequestException error) { return Failure(error.StatusCode, "EMENDA_INVALID_REQUEST"); }
        catch (InvalidDataException) { return Failure(400, "EMENDA_INVALID_REQUEST"); }
    }

    protected virtual bool ReanalysisEnabled => EmendaEnabled && options.TaskReanalysisEnabled;
    protected abstract Task<string> RevisionStudentAsync(string? requested, CancellationToken ct);
    protected virtual bool HasRevisionAccess(EmendaJob job) => true;
    protected virtual bool CanReanalyze(EmendaJob job) => HasRevisionAccess(job);
    protected virtual bool CanEditSubject(int subject) => subject is >= 1 and <= 9;

    [HttpGet("extractions/{id:guid}/reviews")]
    public Task<IActionResult> ReviewItemsAsync(Guid id, [FromQuery] string? studentId, [FromQuery] int version, CancellationToken ct) =>
        ExecuteEmendaAsync(async () =>
        {
            var job = await RequireJobAsync(id, await RevisionStudentAsync(studentId, ct), ct);
            if (!HasRevisionAccess(job)) return Failure(403, "EMENDA_SUBJECT_FORBIDDEN");
            if (version < 1) return Failure(400, "EMENDA_INVALID_REQUEST");
            if (job.Version != version) return Failure(409, "EMENDA_VERSION_CONFLICT");
            var visible = job with { Questions = job.Questions.Where(q => CanEditSubject(q.Question.Subject)).ToList() };
            return Ok(new { success = true, data = await EmendaClient.GetReviewItemsAsync(visible, ct) });
        }, ct);

    protected async Task<IActionResult> ReviewBoundQuestionAsync(EmendaJob job, Guid question, string reviewer, EmendaReviewRequest body, CancellationToken ct)
    {
        if (body.ExpectedVersion < 1) return Failure(400, "EMENDA_INVALID_REQUEST");
        if (job.Version != body.ExpectedVersion) return Failure(409, "EMENDA_VERSION_CONFLICT");
        var item = await RequireMistakeAsync(job, question, ct);
        if (item.ReviewStatus != MistakeReviewStatus.PendingReview) return Failure(409, "EMENDA_REVIEW_REJECTED");
        if (body.ReviewStatus is not (2 or 3) || body.ReturnReason?.Length > 2000 ||
            body.ReviewStatus == 3 && string.IsNullOrWhiteSpace(body.ReturnReason))
            return Failure(400, "EMENDA_INVALID_REQUEST");
        var result = await EmendaClient.ReviewAsync(job.Id, question, body.ExpectedVersion, Guid.Parse(item.Id),
            body.ReviewStatus, reviewer, body.ReturnReason, ct);
        if (!result.Success) return Failure(409, "EMENDA_REVIEW_REJECTED");
        return Ok(new { success = true, data = result });
    }

    protected async Task<EmendaJob> RequireJobAsync(Guid id, string studentId, CancellationToken ct, bool allowProcessing = false)
    {
        var job = await client.GetJobAsync(id, ct);
        if (job.Id != id || !string.Equals(job.StudentId, studentId, StringComparison.OrdinalIgnoreCase))
            throw new EmendaResourceException(403, "EMENDA_FORBIDDEN");
        if (allowProcessing) return job;
        if (job.Status == "AwaitingStart") throw new EmendaResourceException(409, "EMENDA_NOT_STARTED");
        if (job.Status is "Staging" or "Queued" or "Running" || job.ReanalysisStatus is "Queued" or "Running")
            throw new EmendaResourceException(409, "EMENDA_PROCESSING");
        return job;
    }

    protected static EmendaQuestionView RequireQuestion(IEnumerable<EmendaQuestionView> questions, Guid id)
    {
        var question = questions.SingleOrDefault(view => view.Question.Id == id);
        return question ?? throw new EmendaResourceException(404, "EMENDA_NOT_FOUND");
    }

    protected async Task<MistakeItemDto> RequireMistakeAsync(EmendaJob job, Guid questionId, CancellationToken ct)
    {
        var question = RequireQuestion(job.Questions, questionId);
        if (question.ItemId is not { } itemId || question.ItemDeleted)
            throw new EmendaResourceException(404, "EMENDA_NOT_FOUND");
        var item = await client.GetMistakeAsync(itemId, ct);
        if (item is null) throw new EmendaResourceException(404, "EMENDA_NOT_FOUND");
        if (!Guid.TryParse(item.Id, out var actualItem) || actualItem != itemId ||
            !string.Equals(item.StudentId, job.StudentId, StringComparison.OrdinalIgnoreCase) ||
            item.SourceUploadId != $"extract:{job.Id:N}" || item.Subject != question.Question.Subject)
            throw new EmendaResourceException(502, "EMENDA_INVALID_RESPONSE");
        return item;
    }

    protected IActionResult VerifiedImage(EmendaImage image, long expectedLength, string expectedHash, string contentType)
    {
        if (image.Bytes.LongLength != expectedLength || image.ContentType != contentType ||
            !string.Equals(Convert.ToHexStringLower(SHA256.HashData(image.Bytes)), expectedHash, StringComparison.Ordinal))
            throw new EmendaResourceException(502, "EMENDA_INVALID_IMAGE");
        return File(image.Bytes, contentType);
    }

    /// <summary>Full images keep digest verification; display variants are bounded JPEG caches read after the same ownership checks.</summary>
    protected async Task<IActionResult> SizedImageAsync(string? size, Func<Task<IActionResult>> full,
        Func<string, Task<EmendaImage>> variant)
    {
        var display = EmendaImageSize.Normalize(size);
        if (display is null) return Failure(400, "EMENDA_INVALID_REQUEST");
        if (display == EmendaImageSize.Full) return await full();
        var image = await variant(display);
        return File(image.Bytes, image.ContentType);
    }

    protected ObjectResult Failure(int status, string code) => StatusCode(status, new { success = false, errorCode = code });
}
