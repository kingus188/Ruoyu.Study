using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;
using Moq;
using static Ruoyu.Study.Student.Domain.Tests.OverviewTestSupport;
using Repository = Ruoyu.Study.Student.Domain.Tests.PlanStatsTestSupport.Repository;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyPlanStatsServiceTests
{
    [Fact]
    public async Task RepeatedPlanChangesFailAfterTwoAttemptsWithoutMixedCounts()
    {
        var plan = Plan();
        var repository = new Repository { OnOpen = _ => { plan.Version++; return [plan]; } };
        var scope = new Scope();
        await Assert.ThrowsAsync<VocabularyStatisticsUnavailableException>(() =>
            new VocabularyPlanStatsService(repository, scope, new Clock()).GetAsync([plan.Id]));
        Assert.Equal(4, repository.Opens);
        Assert.Equal(4, repository.Disposals);
        Assert.Empty(repository.Scopes);
        Assert.Equal(1, scope.Reads);
    }

    [Fact]
    public async Task DeduplicatesIdsAndPreciseScopeKeysReusesScopesAndPreservesOrderAndMissing()
    {
        var p = Plan(); var second = Plan(); var missing = Guid.NewGuid();
        var repository = new Repository
        {
            Plans = [p, second],
            Counts = new Dictionary<Guid, VocabularyPlanStatsCounts>
            {
                [p.Id] = new(3, 2, 2),
                [second.Id] = new(3, 1, 0)
            }
        };
        p.TotalWords = 2;
        var scope = new Scope
        {
            Entries = [Entry("apple", "a"), Entry("apple", "a"), Entry("apple", "b"),
            Entry("phrase word", "m"), Entry("a\nb", "c"), Entry("a", "b\nc")]
        };
        var clock = new Clock();
        var result = await new VocabularyPlanStatsService(repository, scope, clock).GetAsync([second.Id, missing, p.Id, second.Id]);
        Assert.Equal(new[] { second.Id, missing, p.Id }, result.Select(r => r.PlanId));
        Assert.True(result[1].Missing);
        Assert.Null(result[1].StudentId);
        Assert.Equal(1.5, result[2].LearningProgress);
        Assert.Equal(2, result[2].PreviouslyLearnedWords);
        Assert.Equal(5, repository.Scopes[0].Keys.Count);
        Assert.Same(repository.Scopes[0].Keys, repository.Scopes[1].Keys);
        Assert.Equal(1, scope.Reads); Assert.Equal(1, clock.Reads); Assert.Equal(2, repository.Disposals);
    }

    [Fact]
    public async Task ScopeCacheSeparatesBooksAndExactOrderedUnitListsWithoutDelimiterCollisions()
    {
        var plans = Enumerable.Range(0, 6).Select(_ => Plan()).ToArray();
        plans[0].UnitIds = null; plans[1].UnitIds = []; plans[2].UnitIds = null; plans[2].BookId = "other-book";
        plans[3].UnitIds = ["a\nb"]; plans[4].UnitIds = ["a", "b"]; plans[5].UnitIds = ["b", "a"];
        var repository = new Repository { Plans = plans };
        var reader = new Mock<IVocabularyScopeEntryReader>();
        reader.Setup(r => r.ReadOrderedScopeEntriesAsync(It.IsAny<string>(), It.IsAny<IReadOnlyList<string>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<VocabularyScopeEntry>());
        await new VocabularyPlanStatsService(repository, reader.Object, new Clock()).GetAsync(plans.Select(p => p.Id).ToArray());
        reader.Verify(r => r.ReadOrderedScopeEntriesAsync(It.IsAny<string>(), It.IsAny<IReadOnlyList<string>?>(), It.IsAny<CancellationToken>()), Times.Exactly(5));
        reader.Verify(r => r.ReadOrderedScopeEntriesAsync("other-book", null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(0, 8)]
    [InlineData(480, 8)]
    [InlineData(-720, 8)]
    public async Task ReactivatedPlanExcludesGapBetweenCompleteAndReactivateDays(int offset, int gapDays)
    {
        // 端到端场景 28（缩短）：complete 于 10-01、reactivate 于 10-10 → 扣除 10-02 至 10-09 共 8 天，两端当天仍计入。
        var p = Plan();
        p.CreatedAt = DateTimeOffset.Parse("2026-09-20T12:00:00Z");
        var other = Plan();
        other.CreatedAt = p.CreatedAt;
        var repository = new Repository
        {
            Plans = [p, other],
            Reactivations = new Dictionary<Guid, VocabularyPlanReactivation>
            {
                [p.Id] = new(DateTimeOffset.Parse("2026-10-01T12:00:00Z"), DateTimeOffset.Parse("2026-10-10T12:00:00Z")),
            },
        };
        var result = await new VocabularyPlanStatsService(repository, new Scope(), new Clock()).GetAsync([p.Id, other.Id], offset);
        Assert.Equal(result[1].ElapsedDays - gapDays, result[0].ElapsedDays);
    }

    [Fact]
    public async Task SegmentsAreReadInOrderAndDeduplicatedForScopeKeys()
    {
        var p = Plan();
        p.Segments = [new VocabPlanSegment("book-a", ["u1"]), new VocabPlanSegment("book-b", null)];
        var repository = new Repository { Plans = [p] };
        var reader = new Mock<IVocabularyScopeEntryReader>();
        reader.Setup(r => r.ReadOrderedScopeEntriesAsync("book-a", It.IsAny<IReadOnlyList<string>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Entry("apple", "a"), Entry("pear", "p")]);
        reader.Setup(r => r.ReadOrderedScopeEntriesAsync("book-b", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([Entry("apple", "a"), Entry("plum", "m")]);
        await new VocabularyPlanStatsService(repository, reader.Object, new Clock()).GetAsync([p.Id]);
        Assert.Equal(3, repository.Scopes[0].Keys.Count);
        reader.Verify(r => r.ReadOrderedScopeEntriesAsync("book-a", It.Is<IReadOnlyList<string>?>(u => u != null && u.Single() == "u1"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(1, 0, "2026-10-09T23:30:00Z", "2026-10-10T00:30:00Z", 2, "2026-10-10", "2026-10-11")]
    [InlineData(2, 0, "2026-10-09T23:30:00Z", "2026-10-10T00:30:00Z", 1, "2026-10-10", "2026-10-10")]
    [InlineData(3, -720, "2026-10-09T23:30:00Z", "2026-10-10T00:30:00Z", 1, "2026-10-10", "2026-10-10")]
    [InlineData(2, 840, "2026-10-09T23:30:00Z", "2026-10-10T00:30:00Z", 1, "2026-10-10", "2026-10-10")]
    public async Task CalendarWindowUsesCreatedAndFinalUpdatedInstantsNotStoredUtcStartOrDailyTarget(
        int status, int offset, string created, string updated, int days, string start, string end)
    {
        var p = Plan(); p.Status = (VocabPlanStatus)status; p.CreatedAt = DateTimeOffset.Parse(created);
        p.UpdatedAt = DateTimeOffset.Parse(updated); p.StartDate = new DateOnly(2000, 1, 1); p.DailyNewWords = 100; p.TotalWords = 0;
        var repository = new Repository { Plans = [p], Counts = new Dictionary<Guid, VocabularyPlanStatsCounts> { [p.Id] = new(1, 0, 1) } };
        var result = Assert.Single(await new VocabularyPlanStatsService(repository, new Scope(), new Clock()).GetAsync([p.Id], offset));
        Assert.Equal(days, result.ElapsedDays); Assert.Equal(1d / days, result.CheckInRate); Assert.Equal(0, result.LearningProgress);
        Assert.Equal(DateOnly.Parse(start), repository.Scopes[0].Start); Assert.Equal(DateOnly.Parse(end), repository.Scopes[0].End);
    }

    [Fact]
    public async Task MissingSkipsCatalogAndFailureOrCancellationDisposesSnapshot()
    {
        var repository = new Repository(); var scope = new Scope();
        var service = new VocabularyPlanStatsService(repository, scope, new Clock());
        Assert.True(Assert.Single(await service.GetAsync([Guid.NewGuid()])).Missing); Assert.Equal(0, scope.Reads);
        var p = Plan(); repository.Plans = [p];
        scope.BeforeRead = _ => throw new VocabCatalogUnavailableException();
        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => service.GetAsync([p.Id]));
        using var cancel = new CancellationTokenSource();
        scope.BeforeRead = token => { cancel.Cancel(); token.ThrowIfCancellationRequested(); return Task.CompletedTask; };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetAsync([p.Id], 0, cancel.Token));
        Assert.Equal(3, repository.Disposals);
    }
}
