using Microsoft.EntityFrameworkCore;
using Moq;
using Ruoyu.Study.Library.Domain;
using Ruoyu.Study.Library.Database;
using Ruoyu.Study.Library.Database.Entity;
using Xunit;

namespace Ruoyu.Study.Library.Test;

public class QuestionServiceTests : IDisposable
{
    private readonly Mock<IQuestionDbContextFactory> _mockFactory;
    private readonly QuestionService _service;
    private readonly Dictionary<string, (DbContextOptions<QuestionDbContext> options, string dbName)> _dbOptions = new();
    private readonly string _testId = Guid.NewGuid().ToString();

    public QuestionServiceTests()
    {
        _mockFactory = new Mock<IQuestionDbContextFactory>();
        _service = new QuestionService(_mockFactory.Object);

        _mockFactory.Setup(f => f.Create(It.IsAny<int>(), It.IsAny<int>()))
            .Returns((int subject, int grade) =>
            {
                var key = $"{subject}_{grade}";
                if (!_dbOptions.TryGetValue(key, out var entry))
                {
                    var dbName = $"QuestionDb_{_testId}_{subject}_{grade}";
                    var options = new DbContextOptionsBuilder<QuestionDbContext>()
                        .UseInMemoryDatabase(databaseName: dbName)
                        .Options;
                    _dbOptions[key] = (options, dbName);
                    entry = (options, dbName);
                }
                return new QuestionDbContext(subject, grade, entry.options);
            });
    }

    public void Dispose()
    {
    }

    [Fact]
    public async Task AddAsync_WithValidQuestion_ReturnsQuestion()
    {
        // Arrange
        var question = new Question
        {
            Content = "Test Question",
            Level = 1,
            Type = 1
        };

        // Act
        var result = await _service.AddAsync("user1", question, subject: 1, grade: 1);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.Id);
        Assert.Equal("user1", result.UserId);
        Assert.Equal(1, result.Subject);
        Assert.Equal(1, result.Grade);
    }

    [Fact]
    public async Task AddAsync_WithNullEntity_ThrowsArgumentNullException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _service.AddAsync("user1", null!, subject: 1, grade: 1));
    }

    [Fact]
    public async Task GetAsync_ReturnsQuestion()
    {
        // Arrange
        var question = new Question
        {
            Id = Guid.NewGuid().ToString(),
            Content = "Test Question",
            Subject = 1,
            Grade = 1
        };

        // First add the question via service
        await _service.AddAsync("user1", question, subject: 1, grade: 1);

        // Act
        var result = await _service.GetAsync(question.Id, subject: 1, grade: 1);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(question.Id, result.Id);
    }

    [Fact]
    public async Task SearchAsync_WithKeyword_ReturnsMatchingQuestions()
    {
        // Arrange
        await _service.AddAsync("user1", new Question { Content = "Math Algebra Question", Subject = 1, Grade = 1 }, subject: 1, grade: 1);
        await _service.AddAsync("user1", new Question { Content = "Math Geometry Question", Subject = 1, Grade = 1 }, subject: 1, grade: 1);
        await _service.AddAsync("user1", new Question { Content = "Science Question", Subject = 1, Grade = 1 }, subject: 1, grade: 1);

        // Act
        var (items, totalPages, totalCount) = await _service.SearchAsync(
            keyword: "Math", level: null, type: null, subject: 1, grade: 1, page: 1, size: 10);

        // Assert
        Assert.Equal(2, totalCount);
        Assert.All(items, q => Assert.Contains("Math", q.Content));
    }

    [Fact]
    public async Task SearchAsync_WithLevelFilter_ReturnsFilteredQuestions()
    {
        // Arrange
        await _service.AddAsync("user1", new Question { Content = "Level 1 Question", Level = 1, Subject = 1, Grade = 1 }, subject: 1, grade: 1);
        await _service.AddAsync("user1", new Question { Content = "Level 2 Question", Level = 2, Subject = 1, Grade = 1 }, subject: 1, grade: 1);

        // Act
        var (items, totalPages, totalCount) = await _service.SearchAsync(
            keyword: null, level: 1, type: null, subject: 1, grade: 1, page: 1, size: 10);

        // Assert
        Assert.Equal(1, totalCount);
        Assert.Equal("Level 1 Question", items[0].Content);
    }

    [Fact]
    public async Task SearchAsync_WithPagination_ReturnsPagedResults()
    {
        // Arrange - add 25 questions
        for (int i = 0; i < 25; i++)
        {
            await _service.AddAsync("user1", new Question
            {
                Content = $"PaginationQuestion {i}",
                Subject = 1,
                Grade = 1,
                CreatedAt = DateTime.UtcNow.AddMinutes(-i)
            }, subject: 1, grade: 1);
        }

        // Act
        var (items, totalPages, totalCount) = await _service.SearchAsync(
            keyword: null, level: null, type: null, subject: 1, grade: 1, page: 2, size: 10);

        // Assert
        Assert.Equal(10, items.Count);
        Assert.Equal(3, totalPages);
        Assert.Equal(25, totalCount);
    }

    [Fact]
    public async Task GetByIdsAsync_ReturnsMatchingQuestions()
    {
        // Arrange
        var q1Id = (await _service.AddAsync("user1", new Question { Content = "Q1", Subject = 1, Grade = 1 }, subject: 1, grade: 1))!.Id;
        var q2Id = (await _service.AddAsync("user1", new Question { Content = "Q2", Subject = 1, Grade = 1 }, subject: 1, grade: 1))!.Id;
        var q3Id = (await _service.AddAsync("user1", new Question { Content = "Q3", Subject = 1, Grade = 1 }, subject: 1, grade: 1))!.Id;

        // Act
        var results = await _service.GetByIdsAsync(new List<string> { q1Id, q3Id }, subject: 1, grade: 1);

        // Assert
        Assert.Equal(2, results.Count);
    }
}