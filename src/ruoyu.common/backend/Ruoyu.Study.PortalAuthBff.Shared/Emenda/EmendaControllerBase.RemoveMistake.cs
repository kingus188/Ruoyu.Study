using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;

namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

public sealed record EmendaRemoveMistakeRequest(int ExpectedVersion);

public abstract partial class EmendaControllerBase
{
    [HttpPost("extractions/{id:guid}/questions/{question:guid}/remove-mistake")]
    public Task<IActionResult> RemoveMistakeAsync(Guid id, Guid question, [FromQuery] string? studentId,
        [FromBody] EmendaRemoveMistakeRequest body, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        if (!RevisionsEnabled) return Failure(503, "EMENDA_UNAVAILABLE");
        if (body.ExpectedVersion < 1) return Failure(400, "EMENDA_INVALID_REQUEST");
        var job = await RequireJobAsync(id, await RevisionStudentAsync(studentId, ct), ct);
        var target = RequireQuestion(job.Questions, question);
        if (!CanEditSubject(target.Question.Subject)) return Failure(403, "EMENDA_SUBJECT_FORBIDDEN");
        if (job.Status != "Succeeded" || body.ExpectedVersion != job.Version || target.ItemDeleted || target.Question.Outcome != "incorrect")
            return Failure(409, "EMENDA_CONFLICT");
        if (target.ItemId == null || (await RequireMistakeAsync(job, question, ct)).ReviewStatus != MistakeReviewStatus.PendingReview)
            return Failure(409, "EMENDA_REVIEW_REJECTED");
        await EmendaClient.RemoveMistakeAsync(job, target, ct);
        return Ok(new { success = true, data = new { questionId = question, version = job.Version + 1 } });
    }, ct);
}
