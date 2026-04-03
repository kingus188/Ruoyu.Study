using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Library.Domain;
using Ruoyu.Study.Library.Database;
using Ruoyu.Study.Library.Database.Entity;
using Xunit;

namespace Ruoyu.Study.Library.Test;

public class KnowledgeServiceTests : IDisposable
{
    private readonly LibraryDbContext _dbContext;
    private readonly KnowledgeService _service;

    public KnowledgeServiceTests()
    {
        var options = new DbContextOptionsBuilder<LibraryDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new LibraryDbContext(options);
        _service = new KnowledgeService(_dbContext);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    [Fact]
    public async Task AddAsync_WithNewKnowledge_ReturnsSuccess()
    {
        // Arrange
        var knowledge = new Knowledge
        {
            Name = "Test Knowledge",
            Subject = 1,
            Grade = 1
        };

        // Act
        var (success, isDuplicate) = await _service.AddAsync(knowledge, "user1");

        // Assert
        Assert.True(success);
        Assert.False(isDuplicate);
        Assert.NotNull(knowledge.Id);
        Assert.Equal("user1", knowledge.CreatedBy);
    }

    [Fact]
    public async Task AddAsync_WithDuplicateName_ReturnsDuplicate()
    {
        // Arrange
        var knowledge1 = new Knowledge { Name = "Math", Subject = 1, Grade = 1 };
        var knowledge2 = new Knowledge { Name = "Math", Subject = 1, Grade = 1 };
        await _service.AddAsync(knowledge1, "user1");

        // Act
        var (success, isDuplicate) = await _service.AddAsync(knowledge2, "user2");

        // Assert
        Assert.False(success);
        Assert.True(isDuplicate);
    }

    [Fact]
    public async Task DeleteAsync_WithReferencedKnowledge_ReturnsReferenced()
    {
        // Arrange
        var knowledge = new Knowledge
        {
            Id = Guid.NewGuid().ToString(),
            Name = "Referenced Knowledge",
            IsReferenced = true
        };
        _dbContext.Knowledges.Add(knowledge);
        await _dbContext.SaveChangesAsync();

        // Act
        var (success, isReferenced) = await _service.DeleteAsync(knowledge.Id);

        // Assert
        Assert.False(success);
        Assert.True(isReferenced);
    }

    [Fact]
    public async Task DeleteAsync_WithNonReferencedKnowledge_ReturnsSuccess()
    {
        // Arrange
        var knowledge = new Knowledge
        {
            Id = Guid.NewGuid().ToString(),
            Name = "Normal Knowledge",
            IsReferenced = false
        };
        _dbContext.Knowledges.Add(knowledge);
        await _dbContext.SaveChangesAsync();

        // Act
        var (success, isReferenced) = await _service.DeleteAsync(knowledge.Id);

        // Assert
        Assert.True(success);
        Assert.False(isReferenced);
        Assert.Null(await _dbContext.Knowledges.FindAsync(knowledge.Id));
    }

    [Fact]
    public async Task DeleteAsync_WithNonExistentId_ReturnsNotFound()
    {
        // Act
        var (success, isReferenced) = await _service.DeleteAsync("non-existent-id");

        // Assert
        Assert.False(success);
        Assert.False(isReferenced);
    }

    [Fact]
    public async Task UpdateAsync_WithValidChanges_ReturnsSuccess()
    {
        // Arrange
        var knowledge = new Knowledge
        {
            Id = Guid.NewGuid().ToString(),
            Name = "Original",
            Subject = 1,
            Grade = 1
        };
        _dbContext.Knowledges.Add(knowledge);
        await _dbContext.SaveChangesAsync();

        var updatedKnowledge = new Knowledge
        {
            Id = knowledge.Id,
            Name = "Updated",
            Subject = 2,
            Grade = 2
        };

        // Act
        var (success, isReferenced) = await _service.UpdateAsync(updatedKnowledge, "user2");

        // Assert
        Assert.True(success);
        Assert.False(isReferenced);

        var result = await _dbContext.Knowledges.FindAsync(knowledge.Id);
        Assert.Equal("Updated", result!.Name);
        Assert.Equal(2, result.Subject);
        Assert.Equal(2, result.Grade);
    }

    [Fact]
    public async Task ExistAsync_WithExistingName_ReturnsTrue()
    {
        // Arrange
        _dbContext.Knowledges.Add(new Knowledge { Name = "Math", Subject = 1, Grade = 1 });
        await _dbContext.SaveChangesAsync();

        // Act
        var exists = await _service.ExistAsync("Math");

        // Assert
        Assert.True(exists);
    }

    [Fact]
    public async Task ExistAsync_WithNonExistingName_ReturnsFalse()
    {
        // Act
        var exists = await _service.ExistAsync("NonExistent");

        // Assert
        Assert.False(exists);
    }

    [Fact]
    public async Task GetLikeAsync_ReturnsMatchingNames()
    {
        // Arrange
        _dbContext.Knowledges.AddRange(
            new Knowledge { Name = "Math Algebra", Subject = 1, Grade = 1 },
            new Knowledge { Name = "Math Geometry", Subject = 1, Grade = 1 },
            new Knowledge { Name = "Science Physics", Subject = 1, Grade = 1 }
        );
        await _dbContext.SaveChangesAsync();

        // Act
        var results = await _service.GetLikeAsync("Math");

        // Assert
        Assert.Equal(2, results.Count);
    }

    [Fact]
    public async Task GetChildrenAsync_WithNullParentId_ReturnsRootItems()
    {
        // Arrange
        var parent = new Knowledge { Id = Guid.NewGuid().ToString(), Name = "Parent", Subject = 1, Grade = 1 };
        var child = new Knowledge { Id = Guid.NewGuid().ToString(), Name = "Child", ParentId = parent.Id, Subject = 1, Grade = 1 };
        _dbContext.Knowledges.AddRange(parent, child);
        await _dbContext.SaveChangesAsync();

        // Act
        var results = await _service.GetChildrenAsync(null);

        // Assert
        Assert.Single(results);
        Assert.Equal("Parent", results[0].Name);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsPagedResults()
    {
        // Arrange
        for (int i = 0; i < 25; i++)
        {
            _dbContext.Knowledges.Add(new Knowledge { Name = $"Knowledge {i}", Subject = 1, Grade = 1 });
        }
        await _dbContext.SaveChangesAsync();

        // Act
        var (items, totalPages, totalCount) = await _service.GetAllAsync(1, 10);

        // Assert
        Assert.Equal(10, items.Count);
        Assert.Equal(3, totalPages);
        Assert.Equal(25, totalCount);
    }

    [Fact]
    public async Task GetByGradeAndSubjectAsync_ReturnsFilteredResults()
    {
        // Arrange
        _dbContext.Knowledges.AddRange(
            new Knowledge { Name = "Math Grade 1", Subject = 1, Grade = 1 },
            new Knowledge { Name = "Math Grade 2", Subject = 1, Grade = 2 },
            new Knowledge { Name = "Science Grade 1", Subject = 2, Grade = 1 }
        );
        await _dbContext.SaveChangesAsync();

        // Act
        var (items, totalPages, totalCount) = await _service.GetByGradeAndSubjectAsync(1, 1, 1, 10);

        // Assert
        Assert.Single(items);
        Assert.Equal("Math Grade 1", items[0].Name);
    }
}