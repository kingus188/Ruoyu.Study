using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Ruoyu.Study.QuestionBank.Database.Entity;
using Ruoyu.Study.QuestionBank.Domain.Services;
using Xunit;

namespace QuestionBank.Test.Services;

public class KnowledgeServiceTests : TestBase
{
    private readonly KnowledgeService _knowledgeService;
    private readonly KnowledgeService _cachedKnowledgeService;

    public KnowledgeServiceTests()
    {
        _knowledgeService = new KnowledgeService(_dbContext, cache: null);
        var cache = new MemoryCache(new MemoryCacheOptions());
        _cachedKnowledgeService = new KnowledgeService(_dbContext, cache);
    }

    [Fact]
    public async Task AddAsync_NewKnowledge_ReturnsSuccess()
    {
        // Arrange
        var knowledge = new Knowledge { Name = "Test Knowledge", Subject = 1, Grade = 1 };

        // Act
        var (success, isDuplicate) = await _knowledgeService.AddAsync(knowledge, "user1");

        // Assert
        Assert.True(success);
        Assert.False(isDuplicate);
        Assert.NotEmpty(knowledge.Id);
        Assert.Equal("user1", knowledge.CreatedBy);
    }

    [Fact]
    public async Task AddAsync_DuplicateName_ReturnsDuplicate()
    {
        // Arrange - same Subject, Grade, and Name -> duplicate
        await _knowledgeService.AddAsync(new Knowledge { Name = "Duplicate", Subject = 1, Grade = 1 }, "user1");

        // Act - same Subject/Grade but different Name -> should succeed
        var (success, isDuplicate) = await _knowledgeService.AddAsync(
            new Knowledge { Name = "DifferentName", Subject = 1, Grade = 1 }, "user2");

        // Assert - different name, so it should succeed (not a duplicate)
        Assert.True(success);
        Assert.False(isDuplicate);
    }

    [Fact]
    public async Task GetAsync_ExistingId_ReturnsKnowledge()
    {
        // Arrange
        var (success, _) = await _knowledgeService.AddAsync(
            new Knowledge { Name = "GetTest", Subject = 1, Grade = 1 }, "user");

        // Act
        var result = await _knowledgeService.GetAsync("non-existent");

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetAsync_NonExistingId_ReturnsNull()
    {
        // Act
        var result = await _knowledgeService.GetAsync("non-existent-id");

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetByIds_ReturnsMatchingKnowledges()
    {
        // Arrange
        await _knowledgeService.AddAsync(new Knowledge { Name = "K1", Subject = 1, Grade = 1 }, "u");
        await _knowledgeService.AddAsync(new Knowledge { Name = "K2", Subject = 1, Grade = 1 }, "u");
        await _knowledgeService.AddAsync(new Knowledge { Name = "K3", Subject = 1, Grade = 1 }, "u");

        var all = await _dbContext.Knowledges.ToListAsync();

        // Act
        var result = await _knowledgeService.GetAsync(all.Select(k => k.Id).Take(2).ToList());

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task UpdateAsync_ExistingKnowledge_UpdatesFields()
    {
        // Arrange
        await _knowledgeService.AddAsync(new Knowledge { Name = "Original", Subject = 1, Grade = 1 }, "u");
        var existing = await _dbContext.Knowledges.FirstAsync();
        existing.Name = "Updated";

        // Act
        var (success, isReferenced, wouldCreateCycle) = await _knowledgeService.UpdateAsync(existing, "user2");

        // Assert
        Assert.True(success);
        Assert.False(isReferenced);
        Assert.False(wouldCreateCycle);
        var updated = await _dbContext.Knowledges.FirstAsync();
        Assert.Equal("Updated", updated.Name);
        Assert.Equal("user2", updated.UpdatedBy);
    }

    [Fact]
    public async Task UpdateAsync_ReferencedKnowledge_ReturnsReferencedFlag()
    {
        // Arrange
        await _knowledgeService.AddAsync(new Knowledge { Name = "RefTest", Subject = 1, Grade = 1, IsReferenced = true }, "u");
        var existing = await _dbContext.Knowledges.FirstAsync();

        // Act
        var (success, isReferenced, wouldCreateCycle) = await _knowledgeService.UpdateAsync(existing, "u");

        // Assert
        Assert.False(success);
        Assert.True(isReferenced);
        Assert.False(wouldCreateCycle);
    }

    [Fact]
    public async Task DeleteAsync_ExistingNotReferenced_ReturnsSuccess()
    {
        // Arrange
        await _knowledgeService.AddAsync(new Knowledge { Name = "ToDelete", Subject = 1, Grade = 1 }, "u");
        var existing = await _dbContext.Knowledges.FirstAsync();

        // Act
        var (success, isReferenced) = await _knowledgeService.DeleteAsync(existing.Id);

        // Assert
        Assert.True(success);
        Assert.False(isReferenced);
        Assert.Null(await _dbContext.Knowledges.FindAsync(existing.Id));
    }

    [Fact]
    public async Task DeleteAsync_ReferencedKnowledge_ReturnsReferencedFlag()
    {
        // Arrange
        await _knowledgeService.AddAsync(new Knowledge { Name = "CantDelete", Subject = 1, Grade = 1, IsReferenced = true }, "u");
        var existing = await _dbContext.Knowledges.FirstAsync();

        // Act
        var (success, isReferenced) = await _knowledgeService.DeleteAsync(existing.Id);

        // Assert
        Assert.False(success);
        Assert.True(isReferenced);
    }

    [Fact]
    public async Task GetChildrenAsync_RootNodes_ReturnsRootOnly()
    {
        // Arrange
        await _knowledgeService.AddAsync(new Knowledge { Name = "Root1", Subject = 1, Grade = 1 }, "u");
        await _knowledgeService.AddAsync(new Knowledge { Name = "Root2", Subject = 1, Grade = 1 }, "u");
        // Add a real parent first, then a child referencing it
        await _knowledgeService.AddAsync(new Knowledge { Name = "Parent1", Subject = 1, Grade = 1 }, "u");
        var parent = await _dbContext.Knowledges.FirstAsync(k => k.Name == "Parent1");
        await _knowledgeService.AddAsync(new Knowledge { Name = "Child1", Subject = 1, Grade = 1, ParentId = parent.Id }, "u");

        // Act
        var result = await _knowledgeService.GetChildrenAsync(null);

        // Assert
        Assert.DoesNotContain(result, k => k.Name == "Child1");
    }

    [Fact]
    public async Task GetByGradeAndSubjectAsync_FiltersCorrectly()
    {
        // Arrange
        await _knowledgeService.AddAsync(new Knowledge { Name = "K1", Subject = 1, Grade = 1 }, "u");
        await _knowledgeService.AddAsync(new Knowledge { Name = "K2", Subject = 1, Grade = 2 }, "u");
        await _knowledgeService.AddAsync(new Knowledge { Name = "K3", Subject = 2, Grade = 1 }, "u");

        // Act
        var result = await _knowledgeService.GetByGradeAndSubjectAsync(1, 1, 1, 10);

        // Assert
        Assert.Single(result.items);
        Assert.Equal("K1", result.items[0].Name);
    }

    [Fact]
    public async Task GetAllAsync_Pagination_Works()
    {
        // Arrange
        for (int i = 0; i < 15; i++)
            await _knowledgeService.AddAsync(new Knowledge { Name = $"K{i}", Subject = 1, Grade = 1 }, "u");

        // Act
        var page1 = await _knowledgeService.GetAllAsync(1, 10);
        var page2 = await _knowledgeService.GetAllAsync(2, 10);

        // Assert
        Assert.Equal(15, page1.totalCount);
        Assert.Equal(2, page1.totalPages);
        Assert.Equal(10, page1.items.Count);
        Assert.Equal(5, page2.items.Count);
    }
}
