using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

public abstract partial class EmendaControllerBase
{
    [HttpPost("extractions/{id:guid}/questions/{question:guid}/recrop")]
    public Task<IActionResult> RecropAsync(Guid id, Guid question, [FromQuery] string? studentId, [FromBody] EmendaQuestionEdit body, CancellationToken ct) =>
        SaveQuestionAsync(id, question, studentId, body, false, ct);

    [HttpPost("extractions/{id:guid}/questions/{question:guid}/not-mistake")]
    public Task<IActionResult> CorrectJudgmentAsync(Guid id, Guid question, [FromQuery] string? studentId, [FromBody] EmendaQuestionEdit body, CancellationToken ct) =>
        SaveQuestionAsync(id, question, studentId, body, true, ct);

    private Task<IActionResult> SaveQuestionAsync(Guid id, Guid questionId, string? studentId, EmendaQuestionEdit body, bool correct, CancellationToken ct) =>
        ExecuteEmendaAsync(async () =>
        {
            if (!RevisionsEnabled) return Failure(503, "EMENDA_UNAVAILABLE");
            var job = await RequireJobAsync(id, await RevisionStudentAsync(studentId, ct), ct);
            if (!HasRevisionAccess(job)) return Failure(403, "EMENDA_SUBJECT_FORBIDDEN");
            if (body.ExpectedVersion < 1 || body.RequestKey == Guid.Empty) return Failure(400, "EMENDA_INVALID_REQUEST");
            if (job.Version != body.ExpectedVersion || job.Status != "Succeeded") return Failure(409, "EMENDA_VERSION_CONFLICT");
            if (!correct && (body.Regions is not { Count: >= 1 and <= 32 } || body.Regions.Distinct().Count() != body.Regions.Count ||
                body.Regions.Any(r => !ValidRegion(job, r)))) return Failure(400, "EMENDA_INVALID_REGION");

            var view = RequireQuestion(job.Questions, questionId);
            if (!CanEditSubject(view.Question.Subject)) return Failure(403, "EMENDA_SUBJECT_FORBIDDEN");
            if ((view.Question.Outcome != "incorrect" && (correct || !view.IncludedByRequest)) || view.ItemDeleted || view.ItemId == null) return Failure(409, "EMENDA_ITEM_REQUIRED");
            if (correct && (string.IsNullOrWhiteSpace(body.Reason) || body.Reason.Length > 2000)) return Failure(400, "EMENDA_INVALID_REQUEST");
            if (correct && (await RequireMistakeAsync(job, questionId, ct)).ReviewStatus != Ruoyu.Study.MistakeBff.HttpClients.MistakeReviewStatus.PendingReview)
                return Failure(409, "EMENDA_REVIEW_REJECTED");
            var edited = correct ? view.Question with { Outcome = "correct", Evidence = body.Reason! } : view.Question with { Regions = body.Regions! };
            var savedView = await EmendaClient.UpdateQuestionAsync(job, body.RequestKey,
                correct ? "Correct mistake judgment" : "Update question crops", edited, ct);
            if (savedView.ItemId != view.ItemId) return Failure(502, "EMENDA_INVALID_RESPONSE");
            if (!correct && (savedView.ItemId == null || savedView.ItemDeleted)) return Failure(502, "EMENDA_INVALID_RESPONSE");
            return Ok(new { success = true, data = new { success = true, questionId = edited.Id } });
        }, ct);

    private static bool ValidRegion(EmendaJob job, EmendaRegion? r) => r != null && job.Sources.Any(s => s.Id == r.SourceId) &&
        r.X0 >= 0 && r.Y0 >= 0 && r.X1 <= 1 && r.Y1 <= 1 && r.X0 < r.X1 && r.Y0 < r.Y1;
}
