using Ruoyu.Study.QuestionBank.Database.Entity;
using Ruoyu.Study.QuestionBank.Domain.Services;
using Xunit;

namespace QuestionBank.Test.Services;

public class MistakeServiceTests : TestBase
{
    private readonly MistakeService _mistakeService;

    public MistakeServiceTests()
    {
        _mistakeService = new MistakeService(_dbContext);
    }

    [Fact]
    public async Task AddAsync_ValidMistake_ReturnsMistake()
    {
        // Arrange
        var mistake = new Mistake
        {
            StudentId = "student123",
            Subject = 1,
            Grade = 1,
            Content = "Test mistake",
            CorrectAnswer = "B",
            StudentAnswer = "A"
        };

        // Act
        var result = await _mistakeService.AddAsync(mistake);

        // Assert
        Assert.NotNull(result);
        Assert.NotEmpty(result.Id);
        Assert.Equal("student123", result.StudentId);
        Assert.Equal("Test mistake", result.Content);
        Assert.Equal("B", result.CorrectAnswer);
        Assert.Equal("A", result.StudentAnswer);
    }

    [Fact]
    public async Task GetAsync_ExistingMistake_ReturnsMistake()
    {
        // Arrange
        var mistake = new Mistake { StudentId = "student", Subject = 1, Grade = 1 };
        var added = await _mistakeService.AddAsync(mistake);

        // Act
        var result = await _mistakeService.GetAsync(added.Id);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(added.Id, result.Id);
    }

    [Fact]
    public async Task GetByStudentAsync_CorrectStudent_ReturnsMistake()
    {
        // Arrange
        var mistake = new Mistake { StudentId = "student456", Subject = 1, Grade = 1 };
        var added = await _mistakeService.AddAsync(mistake);

        // Act
        var result = await _mistakeService.GetByStudentAsync(added.Id, "student456");

        // Assert
        Assert.NotNull(result);
        Assert.Equal(added.Id, result.Id);
    }

    [Fact]
    public async Task GetByStudentAsync_WrongStudent_ReturnsNull()
    {
        // Arrange
        var mistake = new Mistake { StudentId = "student789", Subject = 1, Grade = 1 };
        var added = await _mistakeService.AddAsync(mistake);

        // Act
        var result = await _mistakeService.GetByStudentAsync(added.Id, "wrongStudent");

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task SearchAsync_ByStudentId_ReturnsMatchingMistakes()
    {
        // Arrange
        await _mistakeService.AddAsync(new Mistake { StudentId = "s1", Subject = 1, Grade = 1 });
        await _mistakeService.AddAsync(new Mistake { StudentId = "s1", Subject = 2, Grade = 1 });
        await _mistakeService.AddAsync(new Mistake { StudentId = "s2", Subject = 1, Grade = 1 });

        // Act
        var result = await _mistakeService.SearchAsync("s1", null, null, null, null, null, 1, 10);

        // Assert
        Assert.Equal(2, result.totalCount);
    }

    [Fact]
    public async Task SearchAsync_ExcludeArchived_ReturnsActiveMistakes()
    {
        // Arrange
        var mistake1 = new Mistake { StudentId = "s1", Subject = 1, Grade = 1 };
        var mistake2 = new Mistake { StudentId = "s1", Subject = 1, Grade = 1, IsArchived = true };
        await _mistakeService.AddAsync(mistake1);
        await _mistakeService.AddAsync(mistake2);

        // Act
        var result = await _mistakeService.SearchAsync("s1", null, null, null, null, null, 1, 10);

        // Assert
        Assert.Equal(1, result.totalCount);
    }

    [Fact]
    public async Task SearchAsync_DateRange_FiltersCorrectly()
    {
        // Arrange - 直接插入不同日期的错题
        var now = DateTime.UtcNow;
        var m1 = new Mistake { StudentId = "s1", Subject = 1, Grade = 1, Date = now.AddDays(-10) };
        var m2 = new Mistake { StudentId = "s1", Subject = 1, Grade = 1, Date = now.AddDays(-5) };
        var m3 = new Mistake { StudentId = "s1", Subject = 1, Grade = 1, Date = now.AddDays(-1) };
        var m4 = new Mistake { StudentId = "s1", Subject = 1, Grade = 1, Date = now };

        _dbContext.Mistakes.AddRange(m1, m2, m3, m4);
        await _dbContext.SaveChangesAsync();

        // Act - 查询最近7天
        var result = await _mistakeService.SearchAsync(
            "s1", null, null, null,
            now.AddDays(-7), now,
            1, 10);

        // Assert - 应该只有3条：-5天、-1天、今天
        Assert.Equal(3, result.totalCount);
    }

    [Fact]
    public async Task UpdateAsync_ExistingMistake_UpdatesFields()
    {
        // Arrange
        var mistake = new Mistake
        {
            StudentId = "s1",
            Subject = 1,
            Grade = 1,
            Content = "Original",
            Comments = null
        };
        var added = await _mistakeService.AddAsync(mistake);

        var update = new Mistake
        {
            Id = added.Id,
            Content = "Updated",
            Comments = "Added comment"
        };

        // Act
        var success = await _mistakeService.UpdateAsync(update);

        // Assert
        Assert.True(success);
        var updated = await _mistakeService.GetAsync(added.Id);
        Assert.NotNull(updated);
        Assert.Equal("Updated", updated!.Content);
        Assert.Equal("Added comment", updated.Comments);
    }

    [Fact]
    public async Task ArchiveAsync_ExistingMistake_SetsIsArchived()
    {
        // Arrange
        var mistake = new Mistake { StudentId = "s1", Subject = 1, Grade = 1 };
        var added = await _mistakeService.AddAsync(mistake);

        // Act
        var success = await _mistakeService.ArchiveAsync(added.Id);

        // Assert
        Assert.True(success);
        var archived = await _mistakeService.GetAsync(added.Id);
        Assert.True(archived!.IsArchived);
    }

    [Fact]
    public async Task DeleteAsync_ExistingMistake_ReturnsTrue()
    {
        // Arrange
        var mistake = new Mistake { StudentId = "s1", Subject = 1, Grade = 1 };
        var added = await _mistakeService.AddAsync(mistake);

        // Act
        var result = await _mistakeService.DeleteAsync(added.Id);

        // Assert
        Assert.True(result);
        var deleted = await _mistakeService.GetAsync(added.Id);
        Assert.Null(deleted);
    }
}
