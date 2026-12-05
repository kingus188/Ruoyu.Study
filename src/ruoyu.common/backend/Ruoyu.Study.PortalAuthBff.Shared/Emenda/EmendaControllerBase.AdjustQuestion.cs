using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;

namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

public abstract partial class EmendaControllerBase
{
    [HttpPost("extractions/{id:guid}/questions/{question:guid}/adjust")]
    public Task<IActionResult> AdjustQuestionAsync(Guid id, Guid question, [FromQuery] string? studentId,
        [FromBody] EmendaInstructionRequest body, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        var instruction = body.Instruction?.Trim();
        if (body.ExpectedVersion < 1 || body.RequestKey == Guid.Empty || string.IsNullOrEmpty(instruction) || instruction.Length > 2000)
            return Failure(400, "EMENDA_INVALID_HINT");
        var job = await RequireJobAsync(id, await RevisionStudentAsync(studentId, ct), ct, allowProcessing: true);
        var target = RequireQuestion(job.Questions, question);
        if (!CanEditSubject(target.Question.Subject)) return Failure(403, "EMENDA_SUBJECT_FORBIDDEN");
        if (job.Status != "Succeeded" || !target.Question.IsJudgedMistake() || target.ItemDeleted ||
            target.ItemId == null || body.ExpectedVersion > job.Version) return Failure(409, "EMENDA_CONFLICT");
        var item = await RequireMistakeAsync(job, question, ct);
        // An older revision can replay a lost receipt. Emenda checks the key before inference
        // and verifies the live pending item again under the confirmation lock before publication.
        if (body.ExpectedVersion == job.Version && item.ReviewStatus != MistakeReviewStatus.PendingReview)
            return Failure(409, "EMENDA_REVIEW_REJECTED");
        var status = await EmendaClient.AdjustQuestionAsync(job, target, body.ExpectedVersion, body.RequestKey, instruction, ct);
        return Accepted(new { success = true, data = new { jobId = id, questionId = question, requestKey = body.RequestKey, status } });
    }, ct);
}
