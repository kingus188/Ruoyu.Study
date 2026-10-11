using System.Text.Json;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Services;

public sealed class VocabularyPlanStatsService(IVocabularyPlanStatsRepository repository,
    IVocabularyScopeEntryReader scopeReader, TimeProvider clock)
{
    public async Task<IReadOnlyList<VocabularyPlanStats>> GetAsync(IReadOnlyList<Guid> planIds,
        int tzOffsetMinutes = 0, CancellationToken cancellationToken = default)
    {
        if (planIds.Count is < 1 or > 100 || planIds.Contains(Guid.Empty))
            throw new ArgumentException("Send between one and 100 non-empty plan ids.", nameof(planIds));
        if (tzOffsetMinutes is < -720 or > 840) throw new ArgumentOutOfRangeException(nameof(tzOffsetMinutes));
        cancellationToken.ThrowIfCancellationRequested();
        var ids = planIds.Distinct().ToArray();
        var now = clock.GetUtcNow();
        await using var snapshot = await repository.OpenAsync(ids, cancellationToken).ConfigureAwait(false);
        var scopes = new List<VocabularyPlanStatsScope>();
        var cache = new Dictionary<(string Book, string Units), IReadOnlyList<CardKey>>();
        foreach (var plan in snapshot.Plans)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // JSON preserves both columns and ordered units without delimiter collisions.
            var scopeKey = (plan.BookId, plan.UnitIds is { Count: > 0 } ? JsonSerializer.Serialize(plan.UnitIds) : string.Empty);
            if (!cache.TryGetValue(scopeKey, out var keys))
            {
                var entries = await scopeReader.ReadOrderedScopeEntriesAsync(plan.BookId, plan.UnitIds, cancellationToken).ConfigureAwait(false);
                var unique = new HashSet<CardKey>();
                foreach (var entry in entries)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    unique.Add(new CardKey(entry.NormalizedWord, entry.MeaningKey));
                }
                keys = unique.ToArray();
                cache.Add(scopeKey, keys);
            }
            var start = DateOnly.FromDateTime(plan.CreatedAt.ToUniversalTime().AddMinutes(tzOffsetMinutes).DateTime);
            var endInstant = plan.Status == VocabPlanStatus.Active ? now : plan.UpdatedAt;
            var end = DateOnly.FromDateTime(endInstant.ToUniversalTime().AddMinutes(tzOffsetMinutes).DateTime);
            scopes.Add(new(plan.Id, plan.StudentId, keys, start, end));
        }
        var counts = scopes.Count == 0 ? new Dictionary<Guid, VocabularyPlanStatsCounts>()
            : await snapshot.ReadCountsAsync(scopes, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var plans = snapshot.Plans.ToDictionary(p => p.Id);
        var windows = scopes.ToDictionary(s => s.PlanId);
        var results = new List<VocabularyPlanStats>(ids.Length);
        foreach (var id in ids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!plans.TryGetValue(id, out var plan)) { results.Add(new(id, true)); continue; }
            var count = counts.GetValueOrDefault(id) ?? new VocabularyPlanStatsCounts(0, 0, 0);
            var window = windows[id];
            var days = Math.Max(1, window.End.DayNumber - window.Start.DayNumber + 1);
            results.Add(new(id, false, plan.StudentId, plan.Status.ToString(), plan.TotalWords,
                count.LearnedWords, plan.TotalWords == 0 ? 0 : (double)count.LearnedWords / plan.TotalWords,
                count.CheckInDays, days, (double)count.CheckInDays / days, count.PreviouslyLearnedWords));
        }
        return results;
    }
}
