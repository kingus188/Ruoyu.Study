using Microsoft.AspNetCore.Mvc;

namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

public abstract partial class EmendaControllerBase
{
    [HttpPost("extractions/{id:guid}/add-mistake")]
    public Task<IActionResult> AddMistakeAsync(Guid id, [FromQuery] string? studentId, [FromBody] EmendaAddMistakeRequest body, CancellationToken ct) =>
        ExecuteEmendaAsync(async () =>
        {
            if (!RevisionsEnabled) return Failure(503, "EMENDA_UNAVAILABLE");
            var instruction = body.Instruction?.Trim();
            if (body.RequestKey == Guid.Empty || string.IsNullOrEmpty(instruction) || instruction.Length > 2000)
                return Failure(400, "EMENDA_INVALID_REQUEST");
            var job = await RequireJobAsync(id, await RevisionStudentAsync(studentId, ct), ct);
            if (!HasRevisionAccess(job)) return Failure(403, "EMENDA_SUBJECT_FORBIDDEN");
            if (job.Status != "Succeeded" || job.Sources.Count == 0) return Failure(409, "EMENDA_CONFLICT");
            var subjects = Enumerable.Range(1, 9).Where(CanEditSubject).ToArray();
            if (subjects.Length == 0) return Failure(403, "EMENDA_SUBJECT_FORBIDDEN");
            var receipt = await EmendaClient.AddMistakeAsync(job, body.RequestKey, instruction, subjects, ct);
            return Ok(new { success = true, data = new { receipt.QuestionId, receipt.ItemId } });
        }, ct);
}
