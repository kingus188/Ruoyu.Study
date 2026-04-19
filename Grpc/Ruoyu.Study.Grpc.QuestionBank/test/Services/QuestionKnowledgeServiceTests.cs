using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.QuestionBank.Database.Entity;
using Ruoyu.Study.QuestionBank.Domain.Services;
using Xunit;

namespace QuestionBank.Test.Services;

public class QuestionKnowledgeServiceTests : TestBase
{
    private readonly QuestionKnowledgeService _questionKnowledgeService;
    private readonly QuestionService _questionService;
    private readonly KnowledgeService _knowledgeService;

    public QuestionKnowledgeServiceTests()
    {
        _questionKnowledgeService = new QuestionKnowledgeService(_dbContext);
        _questionService = new QuestionService(_dbContext);
        _knowledgeService = new KnowledgeService(_dbContext);
    }

    private async Task<(Question q, Knowledge k)> SetupQuestionAndKnowledge()
    {
        var question = new Question { Subject = 1, Grade = 1 };
        var content = new QuestionContent { Content = "Test" };
        var (q, _) = await _questionService.AddAsync("user", question, content, 1, 1);

        var knowledge = new Knowledge { Name = "TestKnowledge", Subject = 1, Grade = 1 };
        await _knowledgeService.AddAsync(knowledge, "user");

        var k = (await _dbContext.Knowledges.FirstAsync());
        return (q!, k);
    }

    [Fact]
    public async Task TagAsync_ValidQuestionAndKnowledge_CreatesRelation()
    {
        // Arrange
        var (question, knowledge) = await SetupQuestionAndKnowledge();
        var tags = new List<(string, double)> { (knowledge.Id, 1.0) };

        // Act
        var count = await _questionKnowledgeService.TagAsync(question.Id, tags, 1, 1);

        // Assert
        Assert.Equal(1, count);
        var relations = await _dbContext.QuestionKnowledges.Where(qk => qk.QuestionId == question.Id).ToListAsync();
        Assert.Single(relations);
        Assert.Equal(knowledge.Id, relations[0].KnowledgeId);
    }

    [Fact]
    public async Task TagAsync_KnowledgeGradeMismatch_ReturnsZero()
    {
        // Arrange
        var (question, knowledge) = await SetupQuestionAndKnowledge();
        // knowledge is Grade 1, but we tag with Grade 2
        var tags = new List<(string, double)> { (knowledge.Id, 1.0) };

        // Act
        var count = await _questionKnowledgeService.TagAsync(question.Id, tags, 1, 2);

        // Assert
        Assert.Equal(0, count);
    }

    [Fact]
    public async Task TagAsync_KnowledgeSubjectMismatch_ReturnsZero()
    {
        // Arrange
        var (question, knowledge) = await SetupQuestionAndKnowledge();
        // knowledge is Subject 1, but we tag with Subject 2
        var tags = new List<(string, double)> { (knowledge.Id, 1.0) };

        // Act
        var count = await _questionKnowledgeService.TagAsync(question.Id, tags, 2, 1);

        // Assert
        Assert.Equal(0, count);
    }

    [Fact]
    public async Task TagAsync_DuplicateTag_ReturnsZero()
    {
        // Arrange
        var (question, knowledge) = await SetupQuestionAndKnowledge();
        var tags = new List<(string, double)> { (knowledge.Id, 1.0) };
        await _questionKnowledgeService.TagAsync(question.Id, tags, 1, 1);

        // Act - try to tag same knowledge again
        var count = await _questionKnowledgeService.TagAsync(question.Id, tags, 1, 1);

        // Assert
        Assert.Equal(0, count);
    }

    [Fact]
    public async Task TagAsync_NonExistentQuestion_ReturnsZero()
    {
        // Arrange
        var tags = new List<(string, double)> { ("some-knowledge-id", 1.0) };

        // Act
        var count = await _questionKnowledgeService.TagAsync("non-existent-question", tags, 1, 1);

        // Assert
        Assert.Equal(0, count);
    }

    [Fact]
    public async Task TagAsync_MultipleKnowledges_InsertsAll()
    {
        // Arrange
        var question = new Question { Subject = 1, Grade = 1 };
        var content = new QuestionContent { Content = "MultiTagTest" };
        var (q, _) = await _questionService.AddAsync("user", question, content, 1, 1);

        await _knowledgeService.AddAsync(new Knowledge { Name = "K1", Subject = 1, Grade = 1 }, "u");
        await _knowledgeService.AddAsync(new Knowledge { Name = "K2", Subject = 1, Grade = 1 }, "u");
        await _knowledgeService.AddAsync(new Knowledge { Name = "K3", Subject = 1, Grade = 1 }, "u");

        var knowledges = await _dbContext.Knowledges.Where(k => k.Subject == 1 && k.Grade == 1).ToListAsync();
        var tags = knowledges.Select(k => (k.Id, 1.0)).ToList();

        // Act
        var count = await _questionKnowledgeService.TagAsync(q!.Id, tags, 1, 1);

        // Assert
        Assert.Equal(3, count);
    }

    [Fact]
    public async Task RemoveAllTagsAsync_ExistingTags_RemovesAll()
    {
        // Arrange
        var (question, knowledge) = await SetupQuestionAndKnowledge();
        var tags = new List<(string, double)> { (knowledge.Id, 1.0) };
        await _questionKnowledgeService.TagAsync(question.Id, tags, 1, 1);

        // Act
        var success = await _questionKnowledgeService.RemoveAllTagsAsync(question.Id);

        // Assert
        Assert.True(success);
        var relations = await _dbContext.QuestionKnowledges.Where(qk => qk.QuestionId == question.Id).ToListAsync();
        Assert.Empty(relations);
    }

    [Fact]
    public async Task GetByQuestionAsync_ReturnsTaggedKnowledges()
    {
        // Arrange
        var (question, knowledge) = await SetupQuestionAndKnowledge();
        await _questionKnowledgeService.TagAsync(question.Id, new List<(string, double)> { (knowledge.Id, 0.5) }, 1, 1);

        // Act
        var result = await _questionKnowledgeService.GetByQuestionAsync(question.Id);

        // Assert
        Assert.Single(result);
        Assert.Equal(0.5, result[0].Weight);
    }

    [Fact]
    public async Task GetQuestionsByTagAsync_ReturnsQuestionIds()
    {
        // Arrange
        var (question, knowledge) = await SetupQuestionAndKnowledge();
        await _questionKnowledgeService.TagAsync(question.Id, new List<(string, double)> { (knowledge.Id, 1.0) }, 1, 1);

        // Act
        var result = await _questionKnowledgeService.GetQuestionsByTagAsync(knowledge.Id);

        // Assert
        Assert.Single(result);
        Assert.Equal(question.Id, result[0]);
    }

    [Fact]
    public async Task GetQuestionsByTagAsync_NoQuestions_ReturnsEmpty()
    {
        // Act
        var result = await _questionKnowledgeService.GetQuestionsByTagAsync("non-existent-knowledge");

        // Assert
        Assert.Empty(result);
    }
}
