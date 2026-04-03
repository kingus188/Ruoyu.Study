using Microsoft.EntityFrameworkCore;
using Moq;
using Ruoyu.Study.Library.Domain;
using Ruoyu.Study.Library.Database;
using Ruoyu.Study.Library.Database.Entity;
using Xunit;

namespace Ruoyu.Study.Library.Test;

public class QuestionKnowledgeServiceTests : IDisposable
{
    private readonly Mock<IQuestionDbContextFactory> _mockFactory;
    private readonly Mock<IKnowledgeService> _mockKnowledgeService;
    private readonly QuestionKnowledgeService _service;
    private readonly Dictionary<string, DbContextOptions<QuestionDbContext>> _dbOptions = new();

    public QuestionKnowledgeServiceTests()
    {
        _mockFactory = new Mock<IQuestionDbContextFactory>();
        _mockKnowledgeService = new Mock<IKnowledgeService>();
        _service = new QuestionKnowledgeService(_mockFactory.Object, _mockKnowledgeService.Object);

        // Default mock that returns an empty in-memory context for any Create call
        _mockFactory.Setup(f => f.Create(It.IsAny<int>(), It.IsAny<int>()))
            .Returns((int subject, int grade) =>
            {
                var options = new DbContextOptionsBuilder<QuestionDbContext>()
                    .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                    .Options;
                return new QuestionDbContext(subject, grade, options);
            });
    }

    private DbContextOptions<QuestionDbContext> GetOptions(string key)
    {
        if (!_dbOptions.TryGetValue(key, out var options))
        {
            var dbName = $"QKTest_{Guid.NewGuid():N}_{key}";
            options = new DbContextOptionsBuilder<QuestionDbContext>()
                .UseInMemoryDatabase(databaseName: dbName)
                .Options;
            _dbOptions[key] = options;
        }
        return options;
    }

    public void Dispose()
    {
    }

    [Fact]
    public async Task TagAsync_WithValidData_ReturnsTaggedCount()
    {
        // Arrange
        var questionId = Guid.NewGuid().ToString();
        var knowledgeId = Guid.NewGuid().ToString();
        var options = GetOptions("tag_valid");

        using var seedContext = new QuestionDbContext(1, 1, options);
        seedContext.Questions.Add(new Question { Id = questionId, Subject = 1, Grade = 1 });
        seedContext.SaveChanges();

        var knowledge = new Knowledge
        {
            Id = knowledgeId,
            Name = "Math",
            Subject = 1,
            Grade = 1
        };
        seedContext.SaveChanges();

        _mockFactory.Setup(f => f.Create(1, 1))
            .Returns(new QuestionDbContext(1, 1, options));
        _mockKnowledgeService.Setup(s => s.GetAsync(It.IsAny<List<string>>()))
            .ReturnsAsync(new List<Knowledge> { knowledge });

        // Act
        var result = await _service.TagAsync(
            questionId,
            new List<(string, double)> { (knowledgeId, 1.0) },
            subject: 1,
            grade: 1);

        // Assert
        Assert.Equal(1, result);
    }

    [Fact]
    public async Task TagAsync_WithNonExistentQuestion_ReturnsZero()
    {
        // Arrange
        var knowledgeId = Guid.NewGuid().ToString();

        // Act
        var result = await _service.TagAsync(
            Guid.NewGuid().ToString(),
            new List<(string, double)> { (knowledgeId, 1.0) },
            subject: 1,
            grade: 1);

        // Assert
        Assert.Equal(0, result);
    }

    [Fact]
    public async Task TagAsync_WithEmptyTags_ReturnsZero()
    {
        // Act
        var result = await _service.TagAsync(
            Guid.NewGuid().ToString(),
            new List<(string, double)>(),
            subject: 1,
            grade: 1);

        // Assert
        Assert.Equal(0, result);
    }

    [Fact]
    public async Task TagAsync_WithNullQuestionId_ReturnsZero()
    {
        // Act
        var result = await _service.TagAsync(
            null!,
            new List<(string, double)> { (Guid.NewGuid().ToString(), 1.0) },
            subject: 1,
            grade: 1);

        // Assert
        Assert.Equal(0, result);
    }

    [Fact]
    public async Task RemoveAllTagsAsync_RemovesAllTagsFromQuestion()
    {
        // Arrange
        var questionId = Guid.NewGuid().ToString();
        var options = GetOptions("remove_all");

        using var seedContext = new QuestionDbContext(1, 1, options);
        seedContext.Questions.Add(new Question { Id = questionId, Subject = 1, Grade = 1 });
        seedContext.QuestionKnowledges.AddRange(
            new QuestionKnowledge { QuestionId = questionId, KnowledgeId = Guid.NewGuid().ToString() },
            new QuestionKnowledge { QuestionId = questionId, KnowledgeId = Guid.NewGuid().ToString() }
        );
        await seedContext.SaveChangesAsync();

        _mockFactory.Setup(f => f.Create(1, 1))
            .Returns(new QuestionDbContext(1, 1, options));

        // Act
        var result = await _service.RemoveAllTagsAsync(questionId, subject: 1, grade: 1);

        // Assert
        Assert.True(result);
        using var verifyContext = new QuestionDbContext(1, 1, options);
        var remaining = await verifyContext.QuestionKnowledges
            .Where(qk => qk.QuestionId == questionId)
            .ToListAsync();
        Assert.Empty(remaining);
    }

    [Fact]
    public async Task GetByQuestionAsync_ReturnsQuestionTags()
    {
        // Arrange
        var questionId = Guid.NewGuid().ToString();
        var knowledgeId = Guid.NewGuid().ToString();
        var options = GetOptions("get_by_question");

        using var seedContext = new QuestionDbContext(1, 1, options);
        seedContext.Questions.Add(new Question { Id = questionId, Subject = 1, Grade = 1 });
        seedContext.QuestionKnowledges.Add(new QuestionKnowledge
        {
            QuestionId = questionId,
            KnowledgeId = knowledgeId,
            Weight = 0.8
        });
        await seedContext.SaveChangesAsync();

        _mockFactory.Setup(f => f.Create(1, 1))
            .Returns(new QuestionDbContext(1, 1, options));

        // Act
        var result = await _service.GetByQuestionAsync(questionId, subject: 1, grade: 1);

        // Assert
        Assert.Single(result);
        Assert.Equal(knowledgeId, result[0].KnowledgeId);
        Assert.Equal(0.8, result[0].Weight);
    }

    [Fact]
    public async Task GetQuestionsByTagAsync_ReturnsQuestionIds()
    {
        // Arrange
        var knowledgeId = Guid.NewGuid().ToString();
        var q1 = Guid.NewGuid().ToString();
        var q2 = Guid.NewGuid().ToString();
        var options = GetOptions("get_by_tag");

        using var seedContext = new QuestionDbContext(1, 1, options);
        seedContext.Questions.AddRange(
            new Question { Id = q1, Subject = 1, Grade = 1 },
            new Question { Id = q2, Subject = 1, Grade = 1 }
        );
        seedContext.QuestionKnowledges.AddRange(
            new QuestionKnowledge { QuestionId = q1, KnowledgeId = knowledgeId },
            new QuestionKnowledge { QuestionId = q2, KnowledgeId = knowledgeId }
        );
        await seedContext.SaveChangesAsync();

        _mockFactory.Setup(f => f.Create(1, 1))
            .Returns(new QuestionDbContext(1, 1, options));

        // Act
        var result = await _service.GetQuestionsByTagAsync(knowledgeId, subject: 1, grade: 1);

        // Assert
        Assert.Equal(2, result.Count);
    }
}