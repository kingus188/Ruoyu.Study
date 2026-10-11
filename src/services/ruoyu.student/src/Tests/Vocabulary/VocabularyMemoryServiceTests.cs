using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKKT4S 领域服务测试（InMemory）：阶段分类边界、Easy 拒绝、首次建卡与
/// FirstLearnedPlanId 语义。
/// </summary>
public sealed class VocabularyMemoryServiceTests : IDisposable
{
    private static readonly DateTimeOffset Base = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly StudentDbContext _dbContext;
    private readonly VocabularyMemoryService _service;

    public VocabularyMemoryServiceTests()
    {
        var options = new DbContextOptionsBuilder<StudentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _dbContext = new StudentDbContext(options);
        _dbContext.Database.EnsureCreated();
        _service = new VocabularyMemoryService(
            new MemoryCardRepository(_dbContext),
            new MemoryReviewLogRepository(_dbContext),
            new UnitOfWork(_dbContext),
            Options.Create(new VocabularyFsrsOptions()));
    }

    public void Dispose() => _dbContext.Dispose();

    [Fact]
    public void StageBoundariesFollowConfiguredThresholds()
    {
        // 默认阈值：<7 为 Learning，7–21 为 Familiar，≥21 为 Mastered；New 仅在无卡时。
        Assert.Equal(MemoryStage.New, _service.GetStage(null));
        Assert.Equal(MemoryStage.Learning, _service.GetStage(Card(6.99)));
        Assert.Equal(MemoryStage.Familiar, _service.GetStage(Card(7)));
        Assert.Equal(MemoryStage.Familiar, _service.GetStage(Card(20.999)));
        Assert.Equal(MemoryStage.Mastered, _service.GetStage(Card(21)));
    }

    [Fact]
    public async Task RecordAsyncRejectsEasyRating()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _service.RecordAsync(Guid.NewGuid(), "word", "meaning", ReviewRating.Easy, Base));
    }

    [Fact]
    public async Task FirstRatingCreatesCardWithPlanIdAndSecondRatingKeepsIt()
    {
        var student = Guid.NewGuid();
        var plan1 = Guid.NewGuid();
        var plan2 = Guid.NewGuid();

        var card = await _service.RecordAsync(student, "apple", "苹果", ReviewRating.Good, Base, plan1);
        Assert.Equal(1, card.Reps);
        Assert.Equal(MemoryCardState.Learning, card.State);
        Assert.Equal(plan1, card.FirstLearnedPlanId);
        Assert.Equal(Base, card.FirstLearnedAt);

        card = await _service.RecordAsync(student, "apple", "苹果", ReviewRating.Good, Base + TimeSpan.FromMinutes(1), plan2);
        Assert.Equal(2, card.Reps);
        Assert.Equal(plan1, card.FirstLearnedPlanId);
        var logs = await _dbContext.MemoryReviewLogs.OrderBy(l => l.Id).ToListAsync();
        Assert.Equal(new int?[] { 0, 1 }, logs.Select(l => l.StateBefore));
        Assert.Equal(new int?[] { 1, 2 }, logs.Select(l => l.StateAfter));
    }

    [Fact]
    public async Task GetDueAsyncReturnsOnlyDueCardsForStudentAndKeyFilter()
    {
        var student = Guid.NewGuid();
        var other = Guid.NewGuid();
        // apple 到期早于 banana；other 学生的卡不返回。
        await _service.RecordAsync(student, "apple", "苹果", ReviewRating.Again, Base - TimeSpan.FromHours(2));
        await _service.RecordAsync(student, "banana", "香蕉", ReviewRating.Again, Base - TimeSpan.FromHours(1));
        await _service.RecordAsync(other, "apple", "苹果", ReviewRating.Again, Base - TimeSpan.FromHours(2));

        var due = await _service.GetDueAsync(student, Base);
        Assert.Equal(new[] { ("apple", "苹果"), ("banana", "香蕉") },
            due.Select(c => (c.WordKey, c.MeaningKey)).ToArray());

        var filtered = await _service.GetDueAsync(student, Base, [new CardKey("banana", "香蕉")]);
        Assert.Equal(new[] { "banana" }, filtered.Select(c => c.WordKey).ToArray());

        var future = await _service.GetDueAsync(student, Base - TimeSpan.FromHours(3));
        Assert.Empty(future);
    }

    [Fact]
    public async Task CanceledTokenThrowsBeforeAnyWrite()
    {
        var student = Guid.NewGuid();
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _service.RecordAsync(student, "word", "meaning", ReviewRating.Good, Base, null, canceled.Token));

        Assert.Empty(await _dbContext.MemoryCards.ToListAsync());
        Assert.Empty(await _dbContext.MemoryReviewLogs.ToListAsync());
    }

    private static MemoryCardModel Card(double stability) => new()
    {
        StudentId = Guid.NewGuid(),
        WordKey = "word",
        MeaningKey = "meaning",
        State = MemoryCardState.Review,
        Stability = stability,
        Difficulty = 5,
        DueAt = Base,
        Reps = 3,
        Lapses = 0,
        LastReviewedAt = Base,
        FirstLearnedAt = Base,
    };
}
