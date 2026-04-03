using System.Threading.Tasks;
using Ruoyu.Study.QuestionBank.Database.Entity;
using Ruoyu.Study.QuestionBank.Domain.Services;
using Xunit;

namespace QuestionBank.Test.Services;

public class ProcessLogServiceTests : TestBase
{
    private readonly ProcessLogService _processLogService;
    private readonly MistakeService _mistakeService;

    public ProcessLogServiceTests()
    {
        _processLogService = new ProcessLogService(_dbContext);
        _mistakeService = new MistakeService(_dbContext);
    }

    [Fact]
    public async Task AddAsync_ValidMistake_CreatesLog()
    {
        // Arrange
        var mistake = new Mistake { StudentId = "s1", Subject = 1, Grade = 1 };
        var m = await _mistakeService.AddAsync(mistake);

        // Act
        var result = await _processLogService.AddAsync(m!.Id, 1, "分析完成");

        // Assert
        Assert.NotNull(result);
        Assert.Equal(m.Id, result.MistakeId);
        Assert.Equal(1, result.Action);
        Assert.Equal("分析完成", result.Details);
        Assert.NotEmpty(result.Id);
    }

    [Fact]
    public async Task AddAsync_AllActions_CreatesLog()
    {
        // Arrange
        var mistake = new Mistake { StudentId = "s1", Subject = 1, Grade = 1 };
        var m = await _mistakeService.AddAsync(mistake);

        // Act
        var log = await _processLogService.AddAsync(m!.Id, 4, "已掌握");

        // Assert
        Assert.Equal(4, log.Action);
        Assert.Equal("已掌握", log.Details);
    }

    [Fact]
    public async Task GetByMistakeAsync_ExistingLogs_ReturnsLogsInDescOrder()
    {
        // Arrange
        var mistake = new Mistake { StudentId = "s1", Subject = 1, Grade = 1 };
        var m = await _mistakeService.AddAsync(mistake);

        await _processLogService.AddAsync(m!.Id, 1, "创建");
        await Task.Delay(10);
        await _processLogService.AddAsync(m.Id, 2, "分析");
        await Task.Delay(10);
        await _processLogService.AddAsync(m.Id, 3, "练习");

        // Act
        var result = await _processLogService.GetByMistakeAsync(m.Id);

        // Assert
        Assert.Equal(3, result.Count);
        Assert.Equal("练习", result[0].Details);  // newest first
        Assert.Equal("创建", result[2].Details);
    }

    [Fact]
    public async Task GetByMistakeAsync_NoLogs_ReturnsEmpty()
    {
        // Act
        var result = await _processLogService.GetByMistakeAsync("non-existent-mistake");

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task AddAsync_NullDetails_HandlesNull()
    {
        // Arrange
        var mistake = new Mistake { StudentId = "s1", Subject = 1, Grade = 1 };
        var m = await _mistakeService.AddAsync(mistake);

        // Act
        var log = await _processLogService.AddAsync(m!.Id, 1, null);

        // Assert
        Assert.NotNull(log);
        Assert.Null(log.Details);
    }
}
