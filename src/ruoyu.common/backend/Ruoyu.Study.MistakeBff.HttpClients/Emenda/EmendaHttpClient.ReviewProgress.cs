namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed partial class EmendaHttpClient
{
    private sealed record ReviewItem(Guid Id, string StudentId, string SourceUploadId, Guid QuestionId,
        int Subject, string SourceKind, MistakeReviewStatus ReviewStatus);
    private sealed record UploadItems(List<ReviewItem> Items);

    public async Task<EmendaJob> WithReviewProgressAsync(EmendaJob job, IReadOnlySet<int>? subjects, CancellationToken ct)
    {
        if (job.Status != "Succeeded") return job;
        var targets = job.Questions.Where(q => !q.ItemDeleted && (q.Question.Outcome != "correct" || q.IncludedByRequest)).ToList();
        if (targets.Count == 0)
        {
            var reviewed = job.HadRemoval || job.Questions.Any(q => q.ItemDeleted);
            return job with { ReviewProgress = new(reviewed ? "reviewed" : "notRequired", 0) };
        }
        // Unresolved questions normally have no mistake item until someone confirms them.
        var unlinked = targets.Where(q => q.Question.Outcome == "unknown" && q.ItemId == null).ToList();
        var total = unlinked.Count;
        var actionable = unlinked.Count(q => subjects == null || subjects.Contains(q.Question.Subject));
        var boundTargets = targets.Where(q => q.ItemId.HasValue || q.Question.Outcome != "unknown").ToList();
        if (boundTargets.Count == 0)
            return job with { ReviewProgress = new(actionable > 0 ? "pending" : "otherSubjects", actionable) };
        try
        {
            var source = $"extract:{job.Id:N}";
            var result = await ReadAsync<UploadItems>(HttpMethod.Get, $"api/mistakes/by-upload/{Uri.EscapeDataString(source)}", null, ct);
            var byQuestion = job.Questions.ToDictionary(q => q.Question.Id);
            var seen = new HashSet<Guid>();
            var seenItems = new HashSet<Guid>();
            foreach (var item in result.Items)
            {
                Valid(byQuestion.TryGetValue(item.QuestionId, out var target) && !target.ItemDeleted &&
                    target.ItemId == item.Id && item.Id != Guid.Empty && target.Question.Subject == item.Subject &&
                    item.SourceKind == MistakeSourceKind.Extraction && item.SourceUploadId == source &&
                    string.Equals(job.StudentId, item.StudentId, StringComparison.OrdinalIgnoreCase) &&
                    (int)item.ReviewStatus is >= 1 and <= 3 && seen.Add(item.QuestionId) && seenItems.Add(item.Id));
                if (item.ReviewStatus != MistakeReviewStatus.PendingReview ||
                    (target!.Question.Outcome == "correct" && !target.IncludedByRequest)) continue;
                total++;
                if (subjects == null || subjects.Contains(item.Subject)) actionable++;
            }
            Valid(boundTargets.All(q => seen.Contains(q.Question.Id)));
            var state = actionable > 0 ? "pending" : total > 0 ? "otherSubjects" : "reviewed";
            return job with { ReviewProgress = new(state, actionable) };
        }
        catch (EmendaFailureException)
        {
            // A partial or unavailable read cannot establish completion. Keep this upload accessible.
            return job with { ReviewProgress = null };
        }
    }
}
