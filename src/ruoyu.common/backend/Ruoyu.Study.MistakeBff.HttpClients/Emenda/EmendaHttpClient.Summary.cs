namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed partial class EmendaHttpClient
{
    private sealed record SummaryMistake(Guid QuestionId);
    private sealed record GroupCounts(int Subject, int Total, int Incorrect);
    private sealed record SummaryGroup(GroupCounts Summary, List<SummaryMistake> Mistakes);
    private sealed record JobSummary(Guid Id, string Status, int Version, List<SummaryGroup> Groups);

    public async Task<EmendaJob> WithResultSummaryAsync(EmendaJob job, CancellationToken ct, IReadOnlySet<int>? subjects = null)
    {
        var visible = subjects is null ? job : job.ForSubjects(subjects);
        if (job.Status != "Succeeded") return visible;
        var result = await ReadAsync<JobSummary>(HttpMethod.Get, $"{Extractions}/{job.Id:D}/summary", null, ct);
        Valid(result.Id == job.Id && result.Status == job.Status);
        if (result.Version != job.Version) throw Failure(409, "EMENDA_VERSION_CONFLICT");

        long total = 0;
        var byId = job.Questions.ToDictionary(q => q.Question.Id);
        var ids = new HashSet<Guid>();
        foreach (var group in result.Groups)
        {
            var counts = group.Summary;
            Valid(counts.Subject is >= 1 and <= 9 && counts.Total >= group.Mistakes.Count);
            int groupIncorrect = 0;
            foreach (var mistake in group.Mistakes)
            {
                Valid(ids.Add(mistake.QuestionId));
                if (!byId.TryGetValue(mistake.QuestionId, out var view)) throw Failure(502, "EMENDA_INVALID_RESPONSE");
                Valid(view.Question.Subject == counts.Subject);
                if (view.Question.Outcome == "incorrect") groupIncorrect++;
                else if (view.Question.Outcome == "correct") Valid(view.IncludedByRequest);
            }
            Valid(counts.Incorrect == groupIncorrect);
            if (subjects is null || subjects.Contains(counts.Subject)) total += counts.Total;
        }
        Valid(total <= int.MaxValue);
        var mistakes = visible.Questions.Where(q => !q.ItemDeleted && ids.Contains(q.Question.Id)).ToList();
        var incorrect = mistakes.Count(q => q.Question.Outcome == "incorrect");
        var uncertain = mistakes.Count(q => q.Question.Outcome == "unknown");
        var requested = mistakes.Count(q => q.Question.Outcome == "correct" && q.IncludedByRequest);
        return visible with { Summary = new((int)total, incorrect, uncertain, requested, mistakes.Count), Questions = mistakes };
    }
}
