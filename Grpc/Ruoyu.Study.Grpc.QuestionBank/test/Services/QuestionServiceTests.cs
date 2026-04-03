using Ruoyu.Study.QuestionBank.Database.Entity;
using Ruoyu.Study.QuestionBank.Domain.Services;
using Xunit;

namespace QuestionBank.Test.Services;

public class QuestionServiceTests : TestBase
{
    private readonly QuestionService _questionService;

    public QuestionServiceTests()
    {
        _questionService = new QuestionService(_dbContext);
    }

    [Fact]
    public async Task AddAsync_ValidQuestion_ReturnsQuestion()
    {
        // Arrange
        var question = new Question
        {
            Content = "Test question content",
            Subject = 1,
            Grade = 1,
            Level = 1,
            Type = 1
        };

        // Act
        var result = await _questionService.AddAsync("user123", question, 1, 1);

        // Assert
        Assert.NotNull(result);
        Assert.NotEmpty(result.Id);
        Assert.Equal("Test question content", result.Content);
        Assert.Equal("user123", result.UserId);
        Assert.Equal(1, result.Subject);
        Assert.Equal(1, result.Grade);
    }

    [Fact]
    public async Task AddAsync_WithPictures_StoresPicturePaths()
    {
        // Arrange
        var question = new Question
        {
            Content = "Question with pictures",
            Subject = 1,
            Grade = 1,
            PicturePathList = new List<string> { "path1.jpg", "path2.jpg" }
        };

        // Act
        var result = await _questionService.AddAsync("user123", question, 1, 1);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(2, result.PicturePathList.Count);
        Assert.Contains("path1.jpg", result.PicturePathList);
        Assert.Contains("path2.jpg", result.PicturePathList);
    }

    [Fact]
    public async Task GetAsync_ExistingQuestion_ReturnsQuestion()
    {
        // Arrange
        var question = new Question
        {
            Content = "Get test",
            Subject = 1,
            Grade = 1
        };
        var added = await _questionService.AddAsync("user", question, 1, 1);

        // Act
        var result = await _questionService.GetAsync(added.Id);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(added.Id, result.Id);
        Assert.Equal("Get test", result.Content);
    }

    [Fact]
    public async Task GetAsync_NonExistingQuestion_ReturnsNull()
    {
        // Act
        var result = await _questionService.GetAsync("non-existing-id");

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task SearchAsync_BySubjectAndGrade_ReturnsMatchingQuestions()
    {
        // Arrange
        await _questionService.AddAsync("user", new Question { Content = "Q1", Subject = 1, Grade = 1 }, 1, 1);
        await _questionService.AddAsync("user", new Question { Content = "Q2", Subject = 1, Grade = 2 }, 1, 2);
        await _questionService.AddAsync("user", new Question { Content = "Q3", Subject = 2, Grade = 1 }, 2, 1);

        // Act
        var result = await _questionService.SearchAsync(null, null, null, 1, 1, 1, 10);

        // Assert
        Assert.Equal(1, result.totalCount);
        Assert.Single(result.items);
        Assert.Equal("Q1", result.items[0].Content);
    }

    [Fact]
    public async Task SearchAsync_ByLevel_ReturnsMatchingQuestions()
    {
        // Arrange
        await _questionService.AddAsync("user", new Question { Content = "Easy", Subject = 1, Grade = 1, Level = 1 }, 1, 1);
        await _questionService.AddAsync("user", new Question { Content = "Hard", Subject = 1, Grade = 1, Level = 5 }, 1, 1);

        // Act
        var result = await _questionService.SearchAsync(null, 5, null, 1, 1, 1, 10);

        // Assert
        Assert.Equal(1, result.totalCount);
        Assert.Equal("Hard", result.items[0].Content);
    }

    [Fact]
    public async Task SearchAsync_Pagination_Works()
    {
        // Arrange
        for (int i = 0; i < 15; i++)
        {
            await _questionService.AddAsync("user", new Question { Content = $"Q{i}", Subject = 1, Grade = 1 }, 1, 1);
        }

        // Act
        var page1 = await _questionService.SearchAsync(null, null, null, 1, 1, 1, 10);
        var page2 = await _questionService.SearchAsync(null, null, null, 1, 1, 2, 10);

        // Assert
        Assert.Equal(15, page1.totalCount);
        Assert.Equal(2, page1.totalPages);
        Assert.Equal(10, page1.items.Count);
        Assert.Equal(5, page2.items.Count);
    }

    [Fact]
    public async Task DeleteAsync_ExistingQuestion_ReturnsTrue()
    {
        // Arrange
        var question = new Question { Content = "ToDelete", Subject = 1, Grade = 1 };
        var added = await _questionService.AddAsync("user", question, 1, 1);

        // Act
        var result = await _questionService.DeleteAsync(added.Id);

        // Assert
        Assert.True(result);
        var deleted = await _questionService.GetAsync(added.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task DeleteAsync_NonExistingQuestion_ReturnsFalse()
    {
        // Act
        var result = await _questionService.DeleteAsync("non-existing");

        // Assert
        Assert.False(result);
    }
}
