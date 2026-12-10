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
        if (body.ExpectedVersion < 1) return Failure(400, "EMENDA_INVALID_REQUEST");
        var job = await RequireJobAsync(id, await RevisionStudentAsync(studentId, ct), ct);
        var target = RequireQuestion(job.Questions, question);
        if (!CanEditSubject(target.Question.Subject)) return Failure(403, "EMENDA_SUBJECT_FORBIDDEN");
        var requestedCorrect = target.Question.Outcome == "correct" && target.IncludedByRequest;
        if (job.Status != "Succeeded" || body.ExpectedVersion != job.Version || target.ItemDeleted ||
            !(target.Question.IsJudgedMistake() || requestedCorrect))
            return Failure(409, "EMENDA_CONFLICT");
        if (target.ItemId == null || (await RequireMistakeAsync(job, question, ct)).ReviewStatus != MistakeReviewStatus.PendingReview)
            return Failure(409, "EMENDA_REVIEW_REJECTED");
        var (jobArchived, jobDeleted) = await EmendaClient.RemoveMistakeAsync(job, target, ct);
        return Ok(new { success = true, data = new { questionId = question, version = job.Version + 1, jobArchived, jobDeleted } });
    }, ct);
}
