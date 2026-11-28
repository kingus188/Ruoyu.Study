using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

public abstract partial class EmendaControllerBase
{
    [HttpPost("extractions/{id:guid}/analyze-region")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public Task<IActionResult> AnalyzeRegionAsync(Guid id, [FromQuery] string? studentId, [FromBody] EmendaRegionAnalysisRequest body,
        [FromServices] EmendaAnalysisClient analyzer, CancellationToken ct) => ExecuteEmendaAsync(async () =>
    {
        if (!AnalysisEnabled) return Failure(503, "EMENDA_UNAVAILABLE");
        var job = await RequireJobAsync(id, await RevisionStudentAsync(studentId, ct), ct);
        if (!HasRevisionAccess(job)) return Failure(403, "EMENDA_SUBJECT_FORBIDDEN");
        if (job.Status != "Succeeded" || job.Version != body.ExpectedVersion) return Failure(409, "EMENDA_VERSION_CONFLICT");
        if (!ValidRegion(job, body.Region) || body.Width is < 1 or > 1400 || body.Height is < 1 or > 1400 ||
            body.Preview is not { Length: > 30 and <= 2800000 } || !body.Preview.StartsWith("data:image/jpeg;base64,/9j/", StringComparison.Ordinal))
            return Failure(400, "EMENDA_INVALID_REQUEST");
        var subject = RequireQuestion(job.Questions, body.QuestionId).Question.Subject;
        if (!CanEditSubject(subject)) return Failure(403, "EMENDA_SUBJECT_FORBIDDEN");
        var region = body.Region;
        var results = await analyzer.AnalyzeAsync(job.Grade, region, body.Preview, body.Width, body.Height, ct);
        var nearest = results.Where(q => q != null && q.Subject == subject
                && q.Regions is { Count: > 0 and <= 32 } && q.Regions.All(r => ValidRegion(job, r) && r.SourceId == region.SourceId)
                && q.Outcome is "incorrect" or "correct" or "unknown" && !string.IsNullOrWhiteSpace(q.Statement))
            .SelectMany(q => q.Regions.Select(r => new { Question = q, Region = r, Match = Overlap(region, r) }))
            .Where(hit => hit.Match > 0).OrderByDescending(hit => hit.Match).FirstOrDefault();
        return Ok(new { success = true, data = new { question = nearest?.Question, region = nearest?.Region } });
    }, ct);

    private static double Overlap(EmendaRegion a, EmendaRegion b)
    {
        var intersection = Math.Max(0, Math.Min(a.X1, b.X1) - Math.Max(a.X0, b.X0)) * Math.Max(0, Math.Min(a.Y1, b.Y1) - Math.Max(a.Y0, b.Y0));
        return intersection / ((a.X1 - a.X0) * (a.Y1 - a.Y0) + (b.X1 - b.X0) * (b.Y1 - b.Y0) - intersection);
    }
    private static bool ValidRegion(EmendaJob job, EmendaRegion? r) => r != null && job.Sources.Any(s => s.Id == r.SourceId) &&
        r.X0 >= 0 && r.Y0 >= 0 && r.X1 <= 1 && r.Y1 <= 1 && r.X0 < r.X1 && r.Y0 < r.Y1;
}
