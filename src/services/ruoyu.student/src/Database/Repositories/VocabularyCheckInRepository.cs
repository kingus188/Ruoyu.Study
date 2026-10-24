using System.Data;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Database.Repositories;

public sealed class VocabularyCheckInRepository(StudentDbContext context) : IVocabularyCheckInRepository
{
    public async Task<VocabularyCheckInHistory> ReadAsync(Guid studentId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken)
            .ConfigureAwait(false);
        await context.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", cancellationToken).ConfigureAwait(false);
        if (!await context.StudentProfiles.AsNoTracking().AnyAsync(s => s.Id == studentId, cancellationToken).ConfigureAwait(false))
            return new VocabularyCheckInHistory(false, [], []);

        var plans = await context.VocabPlans.AsNoTracking()
            .Where(p => p.StudentId == studentId)
            .Select(p => new { p.Id, p.Status, p.CreatedAt, p.UpdatedAt })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var planIds = plans.Select(p => p.Id).ToList();
        var changes = await context.VocabPlanChanges.AsNoTracking()
            .Where(c => planIds.Contains(c.PlanId)
                && (c.Action == VocabPlanChangeActions.Complete || c.Action == VocabPlanChangeActions.Reactivate))
            .Select(c => new { c.PlanId, c.Action, c.CreatedAt })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var dates = await context.VocabPlanDays.AsNoTracking()
            .Where(d => planIds.Contains(d.PlanId) && d.CompletedAt != null)
            .Select(d => d.LocalDate).Distinct()
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var result = plans.Select(plan =>
        {
            // Latest reactivate and the latest complete before it, as in the plan statistics.
            var reactivatedAt = changes.Where(c => c.PlanId == plan.Id && c.Action == VocabPlanChangeActions.Reactivate)
                .Select(c => (DateTimeOffset?)c.CreatedAt).Max();
            var completedAt = reactivatedAt is null ? null : changes
                .Where(c => c.PlanId == plan.Id && c.Action == VocabPlanChangeActions.Complete && c.CreatedAt <= reactivatedAt)
                .Select(c => (DateTimeOffset?)c.CreatedAt).Max();
            return new VocabularyCheckInPlan(plan.Id, (VocabPlanStatus)plan.Status, plan.CreatedAt, plan.UpdatedAt,
                reactivatedAt is { } reactivated && completedAt is { } completed ? new VocabularyPlanReactivation(completed, reactivated) : null);
        }).ToList();
        // No writes: disposing rolls back the read-only transaction.
        return new VocabularyCheckInHistory(true, result, dates);
    }
}
