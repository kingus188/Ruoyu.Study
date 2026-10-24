using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>Check-in calendar rules: day states, cumulative check-in days across plans and the current streak.</summary>
public sealed class VocabularyCheckInServiceTests
{
    // 2026-10-20 12:00 UTC; with offset 0 today is 2026-10-20.
    private static readonly DateTimeOffset Now = new(2026, 10, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Student = Guid.Parse("00000000-0000-0000-0000-0000000000c1");

    private static DateOnly D(int day, int month = 10) => new(2026, month, day);
    private static DateTimeOffset At(int day, int hour = 8, int month = 10) => new(2026, month, day, hour, 0, 0, TimeSpan.Zero);

    private static VocabularyCheckInPlan Plan(VocabPlanStatus status, int createdDay, int updatedDay = 20, VocabularyPlanReactivation? reactivation = null) =>
        new(Guid.NewGuid(), status, At(createdDay), At(updatedDay), reactivation);

    private static Task<VocabularyCheckIns?> GetAsync(IReadOnlyList<VocabularyCheckInPlan> plans, IReadOnlyCollection<DateOnly> dates,
        int from = 1, int to = 31, int offset = 0, DateTimeOffset? now = null) =>
        new VocabularyCheckInService(new Repository(new VocabularyCheckInHistory(true, plans, dates)), new FixedClock(now ?? Now))
            .GetAsync(Student, D(from), D(to), offset);

    private static string StateOf(VocabularyCheckIns result, int day) => result.Days.Single(d => d.Date == D(day)).State;

    [Fact]
    public async Task DatesAreCheckedInMissedNoPlanPendingOrFuture()
    {
        // Ended plan 10-03..10-08, nothing 10-09..10-11, Active plan from 10-12.
        var plans = new[] { Plan(VocabPlanStatus.Ended, 3, 8), Plan(VocabPlanStatus.Active, 12) };
        var result = (await GetAsync(plans, [D(4), D(5), D(12), D(18), D(19)]))!;

        Assert.Equal(D(20), result.Today);
        Assert.Equal(D(3), result.FirstPlanDate);
        Assert.Equal(31, result.Days.Count);
        Assert.Equal(VocabularyCheckInService.NoPlan, StateOf(result, 2));
        Assert.Equal(VocabularyCheckInService.CheckedIn, StateOf(result, 4));
        Assert.Equal(VocabularyCheckInService.Missed, StateOf(result, 6));
        Assert.Equal(VocabularyCheckInService.Missed, StateOf(result, 8));
        Assert.Equal(VocabularyCheckInService.NoPlan, StateOf(result, 10));
        // A covered day without a check-in (for example a no-task day) is missed.
        Assert.Equal(VocabularyCheckInService.Missed, StateOf(result, 13));
        Assert.Equal(VocabularyCheckInService.Pending, StateOf(result, 20));
        Assert.Equal(VocabularyCheckInService.Future, StateOf(result, 21));
        Assert.Equal(5, result.TotalCheckInDays);
        Assert.Equal(2, result.CurrentStreak);
    }

    [Fact]
    public async Task TodayCheckedInCountsAndPendingTodayDoesNotBreakTheStreak()
    {
        var plans = new[] { Plan(VocabPlanStatus.Active, 15) };
        var pending = (await GetAsync(plans, [D(17), D(18), D(19)]))!;
        Assert.Equal(VocabularyCheckInService.Pending, StateOf(pending, 20));
        Assert.Equal(3, pending.CurrentStreak);

        var done = (await GetAsync(plans, [D(17), D(18), D(19), D(20)]))!;
        Assert.Equal(VocabularyCheckInService.CheckedIn, StateOf(done, 20));
        Assert.Equal(4, done.CurrentStreak);
        Assert.Equal(4, done.TotalCheckInDays);
    }

    [Fact]
    public async Task NoPlanGapsAndPlanSwitchesKeepTheStreakAndTotalsAcrossPlans()
    {
        // Plan A ended on 10-14 after checking in that day; no plan on 10-15..10-16; plan B from 10-17.
        // Plan B also checked in on 10-14 (same date counts once).
        var plans = new[] { Plan(VocabPlanStatus.Ended, 10, 14), Plan(VocabPlanStatus.Active, 17) };
        var result = (await GetAsync(plans, [D(12), D(13), D(14), D(17), D(18), D(19)]))!;

        Assert.Equal(VocabularyCheckInService.NoPlan, StateOf(result, 15));
        Assert.Equal(VocabularyCheckInService.NoPlan, StateOf(result, 16));
        Assert.Equal(6, result.CurrentStreak);
        Assert.Equal(6, result.TotalCheckInDays);
    }

    [Fact]
    public async Task MissedDayStopsTheStreakAndAFreshPlanStartsAtZero()
    {
        var plans = new[] { Plan(VocabPlanStatus.Active, 10) };
        var broken = (await GetAsync(plans, [D(15), D(16), D(18), D(19)]))!;
        Assert.Equal(VocabularyCheckInService.Missed, StateOf(broken, 17));
        Assert.Equal(2, broken.CurrentStreak);

        var yesterdayMissed = (await GetAsync(plans, [D(15), D(16), D(17), D(18)]))!;
        Assert.Equal(0, yesterdayMissed.CurrentStreak);
        Assert.Equal(4, yesterdayMissed.TotalCheckInDays);

        var none = (await GetAsync([], []))!;
        Assert.Null(none.FirstPlanDate);
        Assert.Equal(0, none.CurrentStreak);
        Assert.All(none.Days.Where(d => d.Date < D(20)), d => Assert.Equal(VocabularyCheckInService.NoPlan, d.State));
        Assert.Equal(VocabularyCheckInService.NoPlan, StateOf(none, 20));
    }

    [Fact]
    public async Task ReactivationGapHasNoPlanAndDoesNotBreakTheStreak()
    {
        // Completed on 10-05 (with a check-in), restored on 10-16: 10-06..10-15 had no plan.
        var plan = Plan(VocabPlanStatus.Active, 1, 20, new VocabularyPlanReactivation(At(5, 18), At(16, 3)));
        var result = (await GetAsync([plan], [D(4), D(5), D(16), D(17), D(18), D(19)]))!;

        Assert.Equal(VocabularyCheckInService.NoPlan, StateOf(result, 6));
        Assert.Equal(VocabularyCheckInService.NoPlan, StateOf(result, 15));
        Assert.Equal(VocabularyCheckInService.CheckedIn, StateOf(result, 16));
        Assert.Equal(VocabularyCheckInService.Missed, StateOf(result, 3));
        Assert.Equal(6, result.CurrentStreak);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(720, 21)]
    [InlineData(-720, 20)]
    public async Task TodayAndPlanCoverageFollowTheRequestedOffset(int offset, int today)
    {
        // Created 2026-10-20 20:00 UTC: 10-21 local at +12h.
        var plan = new VocabularyCheckInPlan(Guid.NewGuid(), VocabPlanStatus.Active, new(2026, 10, 20, 20, 0, 0, TimeSpan.Zero), Now, null);
        var result = (await GetAsync([plan], [], 18, 22, offset, new DateTimeOffset(2026, 10, 20, 13, 0, 0, TimeSpan.Zero)))!;
        Assert.Equal(D(today), result.Today);
        Assert.Equal(D(offset == 720 ? 21 : 20), result.FirstPlanDate);
    }

    [Fact]
    public async Task MissingStudentAndInvalidRangesAreRejected()
    {
        var service = new VocabularyCheckInService(new Repository(new VocabularyCheckInHistory(false, [], [])), new FixedClock(Now));
        Assert.Null(await service.GetAsync(Student, D(1), D(31)));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetAsync(Student, D(2), D(1)));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetAsync(Student, D(1), D(2, 12)));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetAsync(Student, D(1), D(2), 841));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetAsync(Guid.Empty, D(1), D(2)));
    }

    private sealed class Repository(VocabularyCheckInHistory history) : IVocabularyCheckInRepository
    {
        public Task<VocabularyCheckInHistory> ReadAsync(Guid studentId, CancellationToken cancellationToken = default) => Task.FromResult(history);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
