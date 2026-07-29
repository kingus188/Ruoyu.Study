using AssistantWebApi.Database;
using AssistantWebApi.Database.Entity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AssistantWebApi.Tests;

/// <summary>
/// Base class that provisions a fresh EF Core InMemory database
/// and registers <see cref="AssistantDbService"/> in a real DI container so
/// that the service's internal <c>CreateScope</c> calls resolve correctly.
/// Each test class instance gets an isolated database.
/// </summary>
public abstract class DbTestBase : IDisposable
{
    private readonly ServiceProvider _provider;

    protected AssistantDbService DbService { get; }

    protected DbTestBase()
    {
        var databaseName = $"assistant_test_{Guid.NewGuid():N}";
        var services = new ServiceCollection();
        services.AddDbContext<AssistantDbContext>(o => o.UseInMemoryDatabase(databaseName));
        services.AddSingleton<AssistantDbService>();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Warning));
        _provider = services.BuildServiceProvider();
        DbService = _provider.GetRequiredService<AssistantDbService>();

        using var scope = _provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<AssistantDbContext>().Database.EnsureCreated();
    }

    protected AssistantDbContext CreateDbContext()
    {
        return _provider.CreateScope().ServiceProvider.GetRequiredService<AssistantDbContext>();
    }

    public void Dispose()
    {
        _provider.Dispose();
    }
}

public class AssistantDbServiceTests : DbTestBase
{
    // ===== IsAssistantByPhone / IsAssistantByUserId =====

    [Fact]
    public void IsAssistantByPhone_NotExists_ReturnsFalse()
    {
        Assert.False(DbService.IsAssistantByPhone("13800138000"));
    }

    [Fact]
    public void IsAssistantByPhone_Exists_ReturnsTrue()
    {
        DbService.AddAssistant("13800138000", [1]);
        Assert.True(DbService.IsAssistantByPhone("13800138000"));
    }

    [Fact]
    public void IsAssistantByUserId_NotExists_ReturnsFalse()
    {
        Assert.False(DbService.IsAssistantByUserId("user-1"));
    }

    [Fact]
    public void IsAssistantByUserId_Exists_ReturnsTrue()
    {
        DbService.AddAssistantByUserId("user-1", [1]);
        Assert.True(DbService.IsAssistantByUserId("user-1"));
    }

    // ===== UpdateUserId =====

    [Fact]
    public void UpdateUserId_AccountNotExists_NoChange()
    {
        DbService.UpdateUserId("13800138000", "user-1");
        Assert.Null(DbService.GetByPhone("13800138000"));
    }

    [Fact]
    public void UpdateUserId_SameUserId_NoChange()
    {
        DbService.AddAssistant("13800138000", [1]);
        DbService.UpdateUserId("13800138000", "user-1");
        DbService.UpdateUserId("13800138000", "user-1");
        var account = DbService.GetByPhone("13800138000");
        Assert.NotNull(account);
        Assert.Equal("user-1", account!.UserId);
    }

    [Fact]
    public void UpdateUserId_DifferentUserId_Updates()
    {
        DbService.AddAssistant("13800138000", [1]);
        DbService.UpdateUserId("13800138000", "user-2");
        var account = DbService.GetByPhone("13800138000");
        Assert.NotNull(account);
        Assert.Equal("user-2", account!.UserId);
    }

    // ===== GetAllAssistants =====

    [Fact]
    public void GetAllAssistants_Empty_ReturnsEmptyList()
    {
        var result = DbService.GetAllAssistants();
        Assert.Empty(result);
    }

    [Fact]
    public void GetAllAssistants_MultipleRecords_ReturnsByCreatedAtDesc()
    {
        DbService.AddAssistant("13800138001", [1]);
        Thread.Sleep(10);
        DbService.AddAssistant("13800138002", [2]);

        var result = DbService.GetAllAssistants();
        Assert.Equal(2, result.Count);
        // Latest inserted should be first (OrderByDescending by Id, equivalent to CreatedAt desc)
        Assert.Equal("13800138002", result[0].Phone);
        Assert.Equal("13800138001", result[1].Phone);
    }

    [Fact]
    public void GetAssistantsPage_FiltersCountsAndReturnsRequestedPage()
    {
        DbService.AddAssistantByUserId("alpha-1", [1, 2], "13800138001", "Alpha One");
        DbService.AddAssistantByUserId("alpha-2", [2], "13800138002", "Alpha Two");
        DbService.AddAssistantByUserId("beta-1", [3], "13800138003", "Beta");

        var (items, total) = DbService.GetAssistantsPage("alpha", 2, 2, 1);

        Assert.Equal(2, total);
        Assert.Single(items);
        Assert.Equal("alpha-1", items[0].UserId);
    }

    // ===== GetByPhone / GetByUserId =====

    [Fact]
    public void GetByPhone_NotExists_ReturnsNull()
    {
        Assert.Null(DbService.GetByPhone("13800138000"));
    }

    [Fact]
    public void GetByPhone_Exists_ReturnsWithSubjects()
    {
        DbService.AddAssistant("13800138000", [1, 2]);
        var account = DbService.GetByPhone("13800138000");
        Assert.NotNull(account);
        Assert.Equal(2, account!.Subjects.Count);
    }

    [Fact]
    public void GetByUserId_NotExists_ReturnsNull()
    {
        Assert.Null(DbService.GetByUserId("user-1"));
    }

    [Fact]
    public void GetByUserId_Exists_ReturnsWithSubjects()
    {
        DbService.AddAssistantByUserId("user-1", [3, 4]);
        var account = DbService.GetByUserId("user-1");
        Assert.NotNull(account);
        Assert.Equal(2, account!.Subjects.Count);
    }

    // ===== AddAssistant / AddAssistantByUserId =====

    [Fact]
    public void AddAssistant_Success_ReturnsWithSubjects()
    {
        var account = DbService.AddAssistant("13800138000", [1, 2, 3], "test-user");
        Assert.Equal("13800138000", account.Phone);
        Assert.Equal("test-user", account.Username);
        Assert.True(account.IsActive);
        Assert.Equal(3, account.Subjects.Count);
        Assert.Contains(account.Subjects, s => s.Subject == 1);
        Assert.Contains(account.Subjects, s => s.Subject == 2);
        Assert.Contains(account.Subjects, s => s.Subject == 3);
    }

    [Fact]
    public void AddAssistantByUserId_Success_ReturnsWithSubjects()
    {
        var account = DbService.AddAssistantByUserId("user-1", [1, 2], "13800138000", "test-user");
        Assert.Equal("user-1", account.UserId);
        Assert.Equal("13800138000", account.Phone);
        Assert.Equal(2, account.Subjects.Count);
    }

    // ===== RemoveAssistantByUserId / RemoveAssistant =====

    [Fact]
    public void RemoveAssistantByUserId_NotExists_ReturnsFalse()
    {
        Assert.False(DbService.RemoveAssistantByUserId("user-1"));
    }

    [Fact]
    public void RemoveAssistantByUserId_Exists_ReturnsTrue()
    {
        DbService.AddAssistantByUserId("user-1", [1]);
        Assert.True(DbService.RemoveAssistantByUserId("user-1"));
        Assert.Null(DbService.GetByUserId("user-1"));
    }

    [Fact]
    public void RemoveAssistant_NotExists_ReturnsFalse()
    {
        Assert.False(DbService.RemoveAssistant("13800138000"));
    }

    [Fact]
    public void RemoveAssistant_Exists_ReturnsTrue()
    {
        DbService.AddAssistant("13800138000", [1]);
        Assert.True(DbService.RemoveAssistant("13800138000"));
        Assert.Null(DbService.GetByPhone("13800138000"));
    }

    // ===== GetSubjectsByUserId / GetSubjectsByPhone =====

    [Fact]
    public void GetSubjectsByUserId_NotExists_ReturnsEmpty()
    {
        var subjects = DbService.GetSubjectsByUserId("user-1");
        Assert.Empty(subjects);
    }

    [Fact]
    public void GetSubjectsByUserId_Exists_ReturnsSubjects()
    {
        DbService.AddAssistantByUserId("user-1", [1, 3]);
        var subjects = DbService.GetSubjectsByUserId("user-1");
        Assert.Equal(2, subjects.Count);
        Assert.Contains(1, subjects);
        Assert.Contains(3, subjects);
    }

    [Fact]
    public void GetSubjectsByPhone_NotExists_ReturnsEmpty()
    {
        var subjects = DbService.GetSubjectsByPhone("13800138000");
        Assert.Empty(subjects);
    }

    [Fact]
    public void GetSubjectsByPhone_Exists_ReturnsSubjects()
    {
        DbService.AddAssistant("13800138000", [2, 4]);
        var subjects = DbService.GetSubjectsByPhone("13800138000");
        Assert.Equal(2, subjects.Count);
        Assert.Contains(2, subjects);
        Assert.Contains(4, subjects);
    }

    // ===== SetSubjectsByUserId =====

    [Fact]
    public void SetSubjectsByUserId_InvalidSubject_ReturnsNull()
    {
        DbService.AddAssistantByUserId("user-1", [1]);
        var result = DbService.SetSubjectsByUserId("user-1", [10]);
        Assert.Null(result);
    }

    [Fact]
    public void SetSubjectsByUserId_NotExists_ReturnsNull()
    {
        var result = DbService.SetSubjectsByUserId("user-1", [1]);
        Assert.Null(result);
    }

    [Fact]
    public void SetSubjectsByUserId_Success_AddsAndRemoves()
    {
        DbService.AddAssistantByUserId("user-1", [1, 2]);
        var result = DbService.SetSubjectsByUserId("user-1", [2, 3]);
        Assert.NotNull(result);
        var subjects = result!.Subjects.Select(s => s.Subject).OrderBy(s => s).ToList();
        Assert.Equal(new List<int> { 2, 3 }, subjects);
    }

    // ===== AddSubjectByUserId =====

    [Fact]
    public void AddSubjectByUserId_InvalidSubject_ReturnsNull()
    {
        DbService.AddAssistantByUserId("user-1", [1]);
        var result = DbService.AddSubjectByUserId("user-1", 10);
        Assert.Null(result);
    }

    [Fact]
    public void AddSubjectByUserId_NotExists_ReturnsNull()
    {
        var result = DbService.AddSubjectByUserId("user-1", 1);
        Assert.Null(result);
    }

    [Fact]
    public void AddSubjectByUserId_AlreadyExists_ReturnsExisting()
    {
        DbService.AddAssistantByUserId("user-1", [1]);
        var result = DbService.AddSubjectByUserId("user-1", 1);
        Assert.NotNull(result);
        Assert.Single(result!.Subjects);
    }

    [Fact]
    public void AddSubjectByUserId_Success_AddsSubject()
    {
        DbService.AddAssistantByUserId("user-1", [1]);
        var result = DbService.AddSubjectByUserId("user-1", 2);
        Assert.NotNull(result);
        Assert.Equal(2, result!.Subjects.Count);
    }

    // ===== RemoveSubjectByUserId =====

    [Fact]
    public void RemoveSubjectByUserId_NotExists_ReturnsNull()
    {
        var result = DbService.RemoveSubjectByUserId("user-1", 1);
        Assert.Null(result);
    }

    [Fact]
    public void RemoveSubjectByUserId_SubjectNotExists_ReturnsAccountUnchanged()
    {
        DbService.AddAssistantByUserId("user-1", [1]);
        var result = DbService.RemoveSubjectByUserId("user-1", 5);
        Assert.NotNull(result);
        Assert.Single(result!.Subjects);
    }

    [Fact]
    public void RemoveSubjectByUserId_Success_RemovesSubject()
    {
        DbService.AddAssistantByUserId("user-1", [1, 2]);
        var result = DbService.RemoveSubjectByUserId("user-1", 1);
        Assert.NotNull(result);
        Assert.Single(result!.Subjects);
        Assert.Equal(2, result.Subjects[0].Subject);
    }

}
