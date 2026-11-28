namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed partial class EmendaHttpClient
{
    private sealed record SummaryMistake(Guid QuestionId);
    private sealed record SummaryGroup(EmendaResultCounts Summary, List<SummaryMistake> Mistakes);
    private sealed record JobSummary(Guid Id, string Status, int Version, List<SummaryGroup> Groups);

    public async Task<EmendaJob> WithResultSummaryAsync(EmendaJob job, CancellationToken ct)
    {
        if (job.Status != "Succeeded") return job;
        var result = await ReadAsync<JobSummary>(HttpMethod.Get, $"{Extractions}/{job.Id:D}/summary", null, ct);
        Valid(result.Id == job.Id && result.Status == job.Status);
        if (result.Version != job.Version) throw Failure(409, "EMENDA_VERSION_CONFLICT");

        long total = 0, incorrect = 0;
        var ids = new HashSet<Guid>();
        foreach (var group in result.Groups)
        {
            var counts = group.Summary;
            Valid(counts.Incorrect >= 0 && counts.Total >= counts.Incorrect && counts.Incorrect == group.Mistakes.Count);
            foreach (var mistake in group.Mistakes) Valid(mistake.QuestionId != Guid.Empty && ids.Add(mistake.QuestionId));
            total += counts.Total;
            incorrect += counts.Incorrect;
        }
        Valid(total <= int.MaxValue);
        var mistakes = job.Questions.Where(q => ids.Contains(q.Question.Id)).ToList();
        Valid(mistakes.Count == ids.Count);
        return job with { Summary = new((int)total, (int)incorrect), Questions = mistakes };
    }
}
