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
        var byId = job.Questions.ToDictionary(q => q.Question.Id);
        var ids = new HashSet<Guid>();
        foreach (var group in result.Groups)
        {
            var counts = group.Summary;
            Valid(counts.Total >= group.Mistakes.Count);
            int groupIncorrect = 0, groupUnknown = 0;
            foreach (var mistake in group.Mistakes)
            {
                Valid(ids.Add(mistake.QuestionId));
                if (!byId.TryGetValue(mistake.QuestionId, out var view)) throw Failure(502, "EMENDA_INVALID_RESPONSE");
                if (view.Question.Outcome == "incorrect") groupIncorrect++;
                else if (view.Question.Outcome == "unknown") groupUnknown++;
                else Valid(view.IncludedByRequest);
            }
            // Emenda counts incorrect judgments only. A question it could not judge is still one of the mistakes to
            // review, so the displayed mistake count adds those; a correct answer collected on request stays correct.
            Valid(counts.Incorrect == groupIncorrect);
            total += counts.Total;
            incorrect += counts.Incorrect + groupUnknown;
        }
        Valid(total <= int.MaxValue);
        var mistakes = job.Questions.Where(q => ids.Contains(q.Question.Id)).ToList();
        return job with { Summary = new((int)total, (int)incorrect), Questions = mistakes };
    }
}
