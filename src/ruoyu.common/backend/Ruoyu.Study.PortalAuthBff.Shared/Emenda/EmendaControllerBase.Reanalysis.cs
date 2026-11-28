using Microsoft.AspNetCore.Mvc;

namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

public sealed record EmendaReanalysisRequest(int ExpectedVersion, Guid RequestKey, string Instruction);

public abstract partial class EmendaControllerBase
{
    [HttpPost("extractions/{id:guid}/reanalyze")]
    public Task<IActionResult> ReanalyzeAsync(Guid id, [FromQuery] string? studentId, [FromBody] EmendaReanalysisRequest body, CancellationToken ct) =>
        ExecuteEmendaAsync(async () =>
        {
            if (!ReanalysisEnabled) return Failure(503, "EMENDA_UNAVAILABLE");
            var instruction = body.Instruction?.Trim();
            if (body.ExpectedVersion < 1 || body.RequestKey == Guid.Empty || string.IsNullOrEmpty(instruction) || instruction.Length > 2000)
                return Failure(400, "EMENDA_INVALID_REQUEST");
            var job = await RequireJobAsync(id, await RevisionStudentAsync(studentId, ct), ct);
            if (!HasRevisionAccess(job)) return Failure(403, "EMENDA_SUBJECT_FORBIDDEN");
            if (job.Status != "Succeeded" || job.Sources.Count == 0 || body.ExpectedVersion > job.Version) return Failure(409, "EMENDA_CONFLICT");
            var subjects = Enumerable.Range(1, 9).Where(CanEditSubject).ToArray();
            if (subjects.Length == 0) return Failure(403, "EMENDA_SUBJECT_FORBIDDEN");
            var version = await EmendaClient.ReanalyzeAsync(job, body.ExpectedVersion, body.RequestKey, instruction, subjects, ct);
            return Ok(new { success = true, data = new { jobId = id, version } });
        }, ct);
}
