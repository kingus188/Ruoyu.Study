namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed partial class EmendaHttpClient
{
    private sealed record UploadItems(List<UploadItem> Items);
    private sealed record UploadItem(Guid Id, string StudentId, int Subject, string SourceUploadId,
        string SourceKind, int ReviewStatus, string RootCause);

    public async Task<Dictionary<Guid, EmendaReviewItem>> GetReviewItemsAsync(EmendaJob job, CancellationToken ct)
    {
        var visible = new Dictionary<Guid, EmendaQuestionView>();
        foreach (var question in job.Questions)
        {
            if (question.ItemId is { } id && !question.ItemDeleted && (question.Question.IsJudgedMistake() || question.IncludedByRequest))
                RequireValidResponse(visible.TryAdd(id, question));
        }
        var reviews = new Dictionary<Guid, EmendaReviewItem>();
        if (visible.Count == 0) return reviews;

        var source = $"extract:{job.Id:N}";
        var result = await ReadAsync<UploadItems>(HttpMethod.Get, $"api/mistakes/by-upload/{source}", null, ct);
        foreach (var item in result.Items)
        {
            if (!visible.TryGetValue(item.Id, out var view)) continue;
            RequireValidResponse(item.SourceKind == MistakeSourceKind.Extraction && item.SourceUploadId == source
                && string.Equals(item.StudentId, job.StudentId, StringComparison.OrdinalIgnoreCase)
                && item.Subject == view.Question.Subject && item.ReviewStatus is >= 1 and <= 3);
            RequireValidResponse(reviews.TryAdd(view.Question.Id, new(item.Id, item.ReviewStatus, item.RootCause)));
        }
        return reviews;
    }

    private sealed record SummaryMistake(Guid QuestionId);
    private sealed record GroupCounts(int Subject, int Total, int Incorrect);
    private sealed record SummaryGroup(GroupCounts Summary, List<SummaryMistake> Mistakes);
    private sealed record JobSummary(Guid Id, string Status, int Version, List<SummaryGroup> Groups);

    public async Task<EmendaJob> WithResultSummaryAsync(EmendaJob job, CancellationToken ct, IReadOnlySet<int>? subjects = null)
    {
        var visible = subjects is null ? job : job.ForSubjects(subjects);
        if (job.Status != "Succeeded") return visible;
        var result = await ReadAsync<JobSummary>(HttpMethod.Get, $"{Extractions}/{job.Id:D}/summary", null, ct);
        RequireValidResponse(result.Id == job.Id && result.Status == job.Status);
        if (result.Version != job.Version) throw Failure(409, "EMENDA_VERSION_CONFLICT");

        long total = 0;
        var byId = job.Questions.ToDictionary(q => q.Question.Id);
        var ids = new HashSet<Guid>();
        foreach (var group in result.Groups)
        {
            var counts = group.Summary;
            RequireValidResponse(counts.Subject is >= 1 and <= 9 && counts.Total >= group.Mistakes.Count);
            int groupIncorrect = 0;
            foreach (var mistake in group.Mistakes)
            {
                RequireValidResponse(ids.Add(mistake.QuestionId));
                if (!byId.TryGetValue(mistake.QuestionId, out var view)) throw Failure(502, "EMENDA_INVALID_RESPONSE");
                RequireValidResponse(view.Question.Subject == counts.Subject);
                if (view.Question.Outcome == "incorrect") groupIncorrect++;
                else if (view.Question.Outcome == "correct") RequireValidResponse(view.IncludedByRequest);
            }
            RequireValidResponse(counts.Incorrect == groupIncorrect);
            if (subjects is null || subjects.Contains(counts.Subject)) total += counts.Total;
        }
        RequireValidResponse(total <= int.MaxValue);
        var mistakes = visible.Questions.Where(q => !q.ItemDeleted && ids.Contains(q.Question.Id)).ToList();
        var incorrect = mistakes.Count(q => q.Question.Outcome == "incorrect");
        var uncertain = mistakes.Count(q => q.Question.Outcome == "unknown");
        var requested = mistakes.Count(q => q.Question.Outcome == "correct" && q.IncludedByRequest);
        return visible with { Summary = new((int)total, incorrect, uncertain, requested, mistakes.Count), Questions = mistakes };
    }
}
