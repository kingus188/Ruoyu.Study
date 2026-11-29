namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

/// <summary>The archive owns the analysis. A retained, matching worksheet can also identify a voluntarily collected correct answer.</summary>
public sealed class WorksheetOutcomeReader(IEmendaHttpClient client, EmendaServiceOptions options)
{
    public async Task<string?> ReadAsync(MistakeItemDto item, CancellationToken ct)
    {
        if (!options.Enabled || item.SourceKind != MistakeSourceKind.Extraction ||
            !item.SourceUploadId.StartsWith("extract:", StringComparison.Ordinal) ||
            !Guid.TryParseExact(item.SourceUploadId.AsSpan(8), "N", out var jobId) ||
            !Guid.TryParse(item.QuestionId, out var questionId) || !Guid.TryParse(item.Id, out var itemId)) return null;

        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TimeSpan.FromSeconds(2));
        try
        {
            var job = await client.GetJobAsync(jobId, budget.Token);
            if (job.Id != jobId || !string.Equals(job.StudentId, item.StudentId, StringComparison.OrdinalIgnoreCase)) return null;
            var view = job.Questions.FirstOrDefault(q => q.ItemId == itemId && !q.ItemDeleted &&
                q.Question.Id == questionId && q.Question.Subject == item.Subject);
            if (view is null || (view.Question.Outcome == "correct" && !view.IncludedByRequest)) return null;
            return view.Question.Outcome;
        }
        catch (EmendaFailureException) { ct.ThrowIfCancellationRequested(); return null; }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return null; }
    }
}
