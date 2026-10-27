using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;
using static Ruoyu.Study.Student.Domain.Tests.OverviewTestSupport;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyOverviewServiceTests
{
    [Fact]
    public async Task HistoricalWordsUseHighestMeaningStageAndKeepDeletedMeaningsAndPhrases()
    {
        var repository = new Repository
        {
            Cards = [Card("apple", "a", 6.999), Card("apple", "b", 21),
            Card("familiar", "c", 7), Card("below", "d", 20.999), Card("take off", "e", 21),
            Card("deleted-from-catalog", "f", 50), Card("null", "g", null)]
        };
        var scope = new Scope();
        var result = await new VocabularyOverviewService(repository, scope, Memory(), new Clock()).GetAsync(TestStudent);
        Assert.NotNull(result);
        Assert.Equal(3, result.VocabularySize);
        Assert.Equal(new VocabularyOverviewStages(0, 1, 2, 3), result.Stages);
        Assert.Null(result.Plan);
        Assert.Equal(7, result.DueReviews);
        Assert.Equal(0, scope.Reads);
        Assert.Equal(1, repository.Disposals);
    }

    [Fact]
    public async Task NewCountsExactScopeKeysAndDistinctWordsIndependentlyOfHistoricalStages()
    {
        var repository = new Repository
        {
            ActivePlan = Plan(),
            Cards = [Card("apple", "known", 21),
            Card("outside", "old", 21), Card("a\nb", "c", 7), Card("changed", "old", 21)]
        };
        var scope = new Scope
        {
            Entries = [Entry("apple", "unknown"), Entry("apple", "known"),
            Entry("new", "1"), Entry("new", "2"), Entry("new", "2"), Entry("a", "b\nc"), Entry("changed", "new")]
        };
        var result = await new VocabularyOverviewService(repository, scope, Memory(), new Clock()).GetAsync(TestStudent);
        Assert.NotNull(result);
        Assert.Equal(3, result.Stages.New);
        Assert.Equal(3, result.VocabularySize);
        Assert.NotNull(result.Plan);
        Assert.Same(repository.ActivePlan, result.Plan);
        Assert.Equal(999, result.Plan.TotalWords);
    }

    [Theory]
    [InlineData(2, 5, 2, 5)]
    [InlineData(10, 30, 10, 30)]
    public async Task NonDefaultThresholdsUseExistingStageClassifier(double familiar, double mastered, double first, double second)
    {
        var repository = new Repository { Cards = [Card("f", "a", first), Card("m", "b", second), Card("l", "c", familiar - 0.01)] };
        var result = await new VocabularyOverviewService(repository, new Scope(),
            Memory(new VocabularyFsrsOptions { FamiliarThresholdDays = familiar, MasteredThresholdDays = mastered }), new Clock()).GetAsync(TestStudent);
        Assert.NotNull(result);
        Assert.Equal(new VocabularyOverviewStages(0, 1, 1, 1), result.Stages);
    }

    [Theory]
    [InlineData(-720, "2026-10-11")]
    [InlineData(0, "2026-10-11")]
    [InlineData(840, "2026-10-11")]
    public async Task OneUtcInstantControlsDueBoundaryAndLocalDate(int offset, string date)
    {
        var clock = new Clock();
        var repository = new Repository
        {
            Cards = Enumerable.Range(0, 101).Select(i => Card("w" + i, "m", 1)).Append(
            Card("future", "m", 1, Now.AddTicks(1))).Append(Card("old-plan", "m", 1, Now.AddYears(-1))).ToArray()
        };
        var result = await new VocabularyOverviewService(repository, new Scope(), Memory(), clock).GetAsync(TestStudent, offset);
        Assert.NotNull(result);
        Assert.Equal(102, result.DueReviews);
        Assert.Equal(DateOnly.Parse(date), result.LocalDate);
        Assert.Equal(Now, result.RequestNow);
        Assert.Equal(1, clock.Reads);
    }

    [Fact]
    public async Task MissingStudentAndEmptyScopeAreReadOnly()
    {
        var repository = new Repository { StudentExists = false };
        var scope = new Scope();
        var service = new VocabularyOverviewService(repository, scope, Memory(), new Clock());
        Assert.Null(await service.GetAsync(TestStudent));
        Assert.Equal(0, scope.Reads);
        repository.StudentExists = true;
        repository.ActivePlan = Plan();
        var result = await service.GetAsync(TestStudent);
        Assert.NotNull(result);
        Assert.Equal(new VocabularyOverviewStages(0, 0, 0, 0), result.Stages);
        Assert.Equal(0, result.DueReviews);
        Assert.Equal(2, repository.Disposals);
    }

    [Fact]
    public async Task CatalogFailureAndCancellationDisposeSnapshotAndPropagate()
    {
        var repository = new Repository { ActivePlan = Plan() };
        var scope = new Scope { BeforeRead = _ => throw new VocabCatalogUnavailableException() };
        var service = new VocabularyOverviewService(repository, scope, Memory(), new Clock());
        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => service.GetAsync(TestStudent));
        using var canceled = new CancellationTokenSource();
        scope.BeforeRead = token => { canceled.Cancel(); token.ThrowIfCancellationRequested(); return Task.CompletedTask; };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetAsync(TestStudent, 0, canceled.Token));
        Assert.Equal(2, repository.Disposals);
        Assert.Empty(repository.Cards);
    }
}
