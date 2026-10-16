using System.Text.Json;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;
using static Ruoyu.Study.Student.Domain.Tests.ErrorProneTestSupport;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyErrorProneServiceTests
{
    [Fact]
    public async Task ExactThresholdsOrKnownForgettingExcludeOnlyMasteredMeaningAndSortBeforePaging()
    {
        var repo = new Repository { Rows = [Row("a", attempts: 3, errors: 1), Row("b", attempts: 5, errors: 2),
            Row("c", attempts: 2, errors: 2), Row("d", attempts: 0, errors: 0, forgets: 2),
            Row("e", stability: 21), Row("e", "other", stability: 20.99), Row("f", forgets: 1)] };
        var result = await BuildService(repo).GetAsync(Guid.NewGuid(), 1, 2);
        Assert.NotNull(result); Assert.Equal(4, result.Total); Assert.Equal(new[] { "b", "e" }, result.Items.Select(x => x.WordKey));
        Assert.Equal(0.4, result.Items[0].ErrorRate); Assert.Equal(0.6, result.Items[0].EnglishToChinese.CorrectRate);
        Assert.Null(result.Items[0].ChineseToEnglish.CorrectRate);
        Assert.Equal(new VocabularyErrorProneItem.Direction(0, 0, null), result.Items[0].FillLetters);
        var second = await BuildService(repo).GetAsync(Guid.NewGuid(), 2, 2);
        Assert.NotNull(second); Assert.Equal(new[] { "f", "d" }, second.Items.Select(x => x.WordKey));
        var forgotten = second.Items[1]; Assert.Null(forgotten.ErrorRate); Assert.Equal(2, forgotten.ForgetCount);
        Assert.Equal(new[] { "recorded-forgetting" }, forgotten.Reasons);
        var beyond = await BuildService(repo).GetAsync(Guid.NewGuid(), 99, 2); Assert.NotNull(beyond); Assert.Empty(beyond.Items); Assert.Equal(4, beyond.Total);
    }
    [Fact]
    public async Task NonDefaultConfigurationAndStagesAreUsedAndReported()
    {
        var config = new VocabularyErrorProneOptions { WindowDays = 7, MinimumAttempts = 1, ErrorRateThreshold = 1, MinimumForgetCount = 1 };
        var repo = new Repository { Rows = [Row("error", attempts: 1, errors: 1, stability: null), Row("lapse", attempts: 0, errors: 0, forgets: 1), Row("mastered", stability: 10)] };
        var result = await BuildService(repo, config, new VocabularyFsrsOptions { FamiliarThresholdDays = 3, MasteredThresholdDays = 10 }).GetAsync(Guid.NewGuid());
        Assert.NotNull(result); Assert.Equal(2, result.Total); Assert.Equal(Now.AddDays(-7), result.WindowStart); Assert.Equal(Now, result.WindowEnd);
        Assert.Equal(new VocabularyErrorProne.ThresholdsDto(7, 1, 1, 1), result.Thresholds);
    }
    [Theory]
    [InlineData(null, 0)] [InlineData(-2, 0)] [InlineData(-31, 1)]
    public async Task IncompleteHistoryKeepsPositiveEvidenceButNeverPublishesCompleteForgetTotal(int? startDays, int unknown)
    {
        var coverage = new VocabularyHistoryCoverage(startDays is null ? null : Now.AddDays(startDays.Value), null, 2, unknown);
        var repo = new Repository { Coverage = coverage, Rows = [Row("known", attempts: 0, errors: 0, forgets: 2, coverage: coverage),
            Row("error", coverage: coverage), Row("unknown-only", attempts: 0, errors: 0, coverage: coverage)] };
        var result = await BuildService(repo).GetAsync(Guid.NewGuid()); Assert.NotNull(result); Assert.True(result.HistoryInsufficient); Assert.Equal(2, result.Total);
        Assert.All(result.Items, item => { Assert.True(item.HistoryInsufficient); Assert.Null(item.ForgetCount); });
        Assert.Equal(2, result.Items.Single(x => x.WordKey == "known").RecordedForgetCount);
    }
    [Fact]
    public async Task GlobalCoverageDoesNotComeFromItemsOrEmptyPage()
    {
        var repo = new Repository { Coverage = new(null, Now.AddDays(-99), 9, 7), Rows = [Row()] };
        var result = await BuildService(repo).GetAsync(Guid.NewGuid(), 2, 20); Assert.NotNull(result); Assert.Empty(result.Items);
        Assert.Equal(7, result.UnknownStateLogCount); Assert.Equal(9, result.KnownStateLogCount); Assert.True(result.HistoryInsufficient); Assert.Equal(Now.AddDays(-99), result.AnswerCoverageStart);
    }
    [Theory]
    [InlineData(1)] [InlineData(2)]
    public async Task SnapshotMapsBothDirectionsAndNeverCopiesOptionIdentifiers(int direction)
    {
        var id = Guid.NewGuid(); var snapshot = JsonSerializer.Serialize(new[] { new { optionId = id, text = direction == 1 ? "Meaning" : "Word" } });
        var repo = new Repository { Rows = [Row(direction: direction, prompt: direction == 1 ? "Word" : "Meaning", snapshot: snapshot, correct: id)] };
        var result = await BuildService(repo).GetAsync(Guid.NewGuid()); Assert.NotNull(result); var item = Assert.Single(result.Items);
        Assert.False(item.SnapshotIncomplete); Assert.Equal("Word", item.Word); Assert.Equal("Meaning", item.Meaning);
    }
    [Theory]
    [InlineData("{", 1)] [InlineData("{}", 1)] [InlineData("[]", 1)] [InlineData("[{\"optionId\":5}]", 1)] [InlineData("[]", 9)]
    public async Task DamagedOrMissingSnapshotFallsBackToOpaqueKeys(string snapshot, int direction)
    {
        var repo = new Repository { Rows = [Row("a\nb", "c", direction: direction, prompt: "prompt", snapshot: snapshot, correct: Guid.NewGuid())] };
        var result = await BuildService(repo).GetAsync(Guid.NewGuid()); Assert.NotNull(result); var item = Assert.Single(result.Items);
        Assert.True(item.SnapshotIncomplete); Assert.Equal("a\nb", item.Word); Assert.Equal("c", item.Meaning);
    }
    [Theory]
    [InlineData("Saved word", "Saved meaning", false)]
    [InlineData(null, "Saved meaning", true)]
    [InlineData("", "Saved meaning", true)]
    [InlineData("  ", "Saved meaning", true)]
    [InlineData("Saved word", null, true)]
    [InlineData("Saved word", "", true)]
    [InlineData("Saved word", "  ", true)]
    public async Task FillLettersDisplayRequiresOnlySavedWordAndPrompt(string? word, string? prompt, bool incomplete)
    {
        var repo = new Repository { Rows = [Row("opaque-word", "opaque-meaning", direction: 3, prompt: prompt, answerWord: word)] };
        var result = await BuildService(repo).GetAsync(Guid.NewGuid()); Assert.NotNull(result); var item = Assert.Single(result.Items);
        Assert.Equal(incomplete, item.SnapshotIncomplete);
        Assert.Equal(incomplete ? "opaque-word" : word, item.Word);
        Assert.Equal(incomplete ? "opaque-meaning" : prompt, item.Meaning);
    }
    [Fact]
    public async Task MissingStudentCancellationAndFailureDisposeAndInvalidInputNeverOpens()
    {
        var repo = new Repository { StudentExists = false }; Assert.Null(await BuildService(repo).GetAsync(Guid.NewGuid())); Assert.Equal(1, repo.Disposals);
        await Assert.ThrowsAsync<ArgumentException>(() => BuildService(repo).GetAsync(Guid.Empty));
        await Assert.ThrowsAsync<ArgumentException>(() => BuildService(repo).GetAsync(Guid.NewGuid(), int.MaxValue, 100)); Assert.Equal(1, repo.Opens);
        repo.StudentExists = true; repo.BeforeRead = _ => throw new InvalidOperationException("fixture");
        await Assert.ThrowsAsync<InvalidOperationException>(() => BuildService(repo).GetAsync(Guid.NewGuid())); Assert.Equal(2, repo.Disposals);
        using var cancel = new CancellationTokenSource(); repo.BeforeRead = _ => { cancel.Cancel(); return Task.CompletedTask; };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => BuildService(repo).GetAsync(Guid.NewGuid(), cancellationToken: cancel.Token)); Assert.Equal(3, repo.Disposals);
    }
    [Fact]
    public void OptionsRejectOnlyInvalidKeysWithoutEchoingValues()
    {
        var validate = new VocabularyErrorProneOptionsValidation(); Assert.True(validate.Validate(null, new()).Succeeded);
        foreach (var config in new[] { new VocabularyErrorProneOptions { WindowDays = 0 }, new VocabularyErrorProneOptions { WindowDays = 3651 },
            new VocabularyErrorProneOptions { MinimumAttempts = 0 }, new VocabularyErrorProneOptions { MinimumForgetCount = 0 },
            new VocabularyErrorProneOptions { ErrorRateThreshold = double.NaN }, new VocabularyErrorProneOptions { ErrorRateThreshold = double.PositiveInfinity },
            new VocabularyErrorProneOptions { ErrorRateThreshold = -0.1 }, new VocabularyErrorProneOptions { ErrorRateThreshold = 1.1 } })
        { var result = validate.Validate(null, config); Assert.True(result.Failed); Assert.All(result.Failures, failure => Assert.StartsWith("VocabularyLearning:ErrorProne:", failure)); }
        Assert.True(validate.Validate(null, new() { WindowDays = 3650, ErrorRateThreshold = 0 }).Succeeded);
    }
}
