using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;
using static Ruoyu.Study.Student.Domain.Tests.WordListTestSupport;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyWordListServiceTests
{
    [Fact]
    public async Task MasteredGroupsByWordLikeVocabularySizeAndListsEveryLearnedMeaningMasteredFirst()
    {
        var repo = new Repository { Cards = [
            Card("light", "b-heavy", stability: 3, reviewedDays: -1),
            Card("light", "a-lamp", stability: 30, reviewedDays: -5),
            Card("apple", stability: 21, reviewedDays: -2),
            Card("borrow", stability: 20.99, reviewedDays: 0),
            Card("cat", stability: 40, reviewedDays: -5),
        ] };
        var result = await BuildService(repo).GetAsync(Guid.NewGuid(), VocabularyWordList.MasteredView, null);
        Assert.NotNull(result);
        Assert.Equal(3, result.Total);
        Assert.Equal(new VocabularyWordList.CountsDto(3, 0), result.Counts);
        // Latest mastered-meaning review first; ties by word key. light's newer review is not mastered and does not count.
        Assert.Equal(new[] { "apple", "cat", "light" }, result.Items.Select(item => item.WordKey));
        var light = result.Items[2];
        Assert.Equal(new[] { "a-lamp", "b-heavy" }, light.Meanings.Select(meaning => meaning.MeaningKey));
        Assert.Equal(new[] { "mastered", "learning" }, light.Meanings.Select(meaning => meaning.Stage));
    }

    [Fact]
    public async Task DueListsOneMeaningPerItemMostOverdueFirstAndExcludesFutureCards()
    {
        var repo = new Repository { Cards = [
            Card("b", dueDays: 0), Card("a", "y", dueDays: -3), Card("a", "x", dueDays: -3),
            Card("c", stability: 30, dueDays: -1), Card("future", dueDays: 1),
        ] };
        var result = await BuildService(repo).GetAsync(Guid.NewGuid(), VocabularyWordList.DueView, null);
        Assert.NotNull(result);
        Assert.Equal(4, result.Total);
        Assert.Equal(new VocabularyWordList.CountsDto(1, 4), result.Counts);
        Assert.Equal(new[] { "a/x", "a/y", "c/m", "b/m" },
            result.Items.Select(item => $"{item.WordKey}/{Assert.Single(item.Meanings).MeaningKey}"));
        Assert.Equal("mastered", result.Items[2].Meanings[0].Stage);
    }

    [Fact]
    public async Task SearchTrimsAndMatchesWordKeyIgnoringCaseWithoutChangingCounts()
    {
        var repo = new Repository { Cards = [Card("look after", stability: 30), Card("book", stability: 30), Card("apple", stability: 30)] };
        var result = await BuildService(repo).GetAsync(Guid.NewGuid(), VocabularyWordList.MasteredView, "  OOK ");
        Assert.NotNull(result);
        Assert.Equal("OOK", result.Query);
        Assert.Equal(2, result.Total);
        Assert.Equal(3, result.Counts.Mastered);
        Assert.Equal(new[] { "book", "look after" }, result.Items.Select(item => item.WordKey).Order(StringComparer.Ordinal));
        var blank = await BuildService(repo).GetAsync(Guid.NewGuid(), VocabularyWordList.MasteredView, "   ");
        Assert.NotNull(blank); Assert.Null(blank.Query); Assert.Equal(3, blank.Total);
    }

    [Fact]
    public async Task PagingReadsSnapshotsOnlyForThePageAndBeyondLastPageSkipsSnapshotRead()
    {
        var repo = new Repository { Cards = Enumerable.Range(0, 5).Select(i => Card($"w{i}", stability: 30, reviewedDays: -i)).ToArray() };
        var second = await BuildService(repo).GetAsync(Guid.NewGuid(), VocabularyWordList.MasteredView, null, page: 2, size: 2);
        Assert.NotNull(second);
        Assert.Equal(new[] { "w2", "w3" }, second.Items.Select(item => item.WordKey));
        Assert.Equal(new[] { "w2", "w3" }, Assert.Single(repo.SnapshotRequests).Select(key => key.WordKey));
        var beyond = await BuildService(repo).GetAsync(Guid.NewGuid(), VocabularyWordList.MasteredView, null, page: 9, size: 2);
        Assert.NotNull(beyond); Assert.Empty(beyond.Items); Assert.Equal(5, beyond.Total);
        Assert.Single(repo.SnapshotRequests);
        Assert.Equal(2, repo.Disposals);
    }

    [Fact]
    public async Task DisplayTextComesFromSnapshotsAndFallsBackToKeysPerMeaning()
    {
        var repo = new Repository { Cards = [Card("light", "lamp", stability: 30), Card("light", "heavy", stability: 30), Card("gone", stability: 30, reviewedDays: -9)] };
        repo.Displays[new CardKey("light", "heavy")] = Display("Light", "adj. 轻的");
        var result = await BuildService(repo).GetAsync(Guid.NewGuid(), VocabularyWordList.MasteredView, null);
        Assert.NotNull(result);
        var light = result.Items.Single(item => item.WordKey == "light");
        Assert.Equal("Light", light.Word); Assert.False(light.SnapshotIncomplete);
        Assert.Equal("adj. 轻的", light.Meanings.Single(m => m.MeaningKey == "heavy").Meaning);
        var lamp = light.Meanings.Single(m => m.MeaningKey == "lamp");
        Assert.True(lamp.SnapshotIncomplete); Assert.Equal("lamp", lamp.Meaning);
        var gone = result.Items.Single(item => item.WordKey == "gone");
        Assert.True(gone.SnapshotIncomplete); Assert.Equal("gone", gone.Word);
    }

    [Fact]
    public async Task MeaningCarriesScheduleFactsAndConfiguredThresholdsDecideMastery()
    {
        var repo = new Repository { Cards = [Card("word", stability: 10, dueDays: 4, reviewedDays: -2, reps: 7, lapses: 2)] };
        var defaults = await BuildService(repo).GetAsync(Guid.NewGuid(), VocabularyWordList.MasteredView, null);
        Assert.NotNull(defaults); Assert.Empty(defaults.Items);
        var custom = await BuildService(repo, new VocabularyFsrsOptions { FamiliarThresholdDays = 3, MasteredThresholdDays = 10 })
            .GetAsync(Guid.NewGuid(), VocabularyWordList.MasteredView, null);
        Assert.NotNull(custom);
        var meaning = Assert.Single(Assert.Single(custom.Items).Meanings);
        Assert.Equal(("mastered", 7, 2), (meaning.Stage, meaning.Reps, meaning.Lapses));
        Assert.Equal((Now.AddDays(4), Now.AddDays(-30), Now.AddDays(-2)), (meaning.DueAt, meaning.FirstLearnedAt, meaning.LastReviewedAt));
        Assert.Equal(Now, custom.RequestNow);
    }

    [Fact]
    public async Task MissingStudentReturnsNullAndReleasesSnapshot()
    {
        var repo = new Repository { StudentExists = false };
        Assert.Null(await BuildService(repo).GetAsync(Guid.NewGuid(), VocabularyWordList.DueView, null));
        Assert.Equal(1, repo.Disposals);
    }

    [Theory]
    [InlineData("other", null, 1, 20)]
    [InlineData("due", "123456789012345678901234567890123456789012345678901", 1, 20)]
    [InlineData("due", null, 0, 20)]
    [InlineData("due", null, 1, 101)]
    public async Task InvalidArgumentsNeverOpenTheDatabase(string view, string? query, int page, int size)
    {
        var repo = new Repository();
        await Assert.ThrowsAsync<ArgumentException>(() => BuildService(repo).GetAsync(Guid.NewGuid(), view, query, page, size));
        await Assert.ThrowsAsync<ArgumentException>(() => BuildService(repo).GetAsync(Guid.Empty, "due", null));
        Assert.Equal(0, repo.Opens);
    }
}
