using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public class StudentProfileDomainServiceTests : TestBase
{
    private readonly StudentProfileDomainService _service;

    public StudentProfileDomainServiceTests()
    {
        _service = new StudentProfileDomainService(_profileRepository, _mappingRepository, _unitOfWork);
    }

    [Fact]
    public async Task CreateAsync_ValidData_CreatesProfileWithUserMapping()
    {
        var userIds = new List<string> { "user-001" };
        var profile = await _service.CreateAsync("Test Student", Grade.Middle3, userIds);

        Assert.NotEqual(Guid.Empty, profile.Id);
        Assert.Equal("Test Student", profile.Name);
        Assert.Equal(Grade.Middle3, profile.Grade);
        Assert.Equal(userIds, profile.UserIds);
    }

    [Fact]
    public async Task CreateAsync_MultipleUsers_CreatesProfileWithAllMappings()
    {
        var userIds = new List<string> { "user-001", "user-002", "user-003" };
        var profile = await _service.CreateAsync("Test Student", Grade.Middle3, userIds);

        Assert.Equal(3, profile.UserIds.Count);
    }

    [Fact]
    public async Task GetByIdAsync_ExistingId_ReturnsProfileWithUserIds()
    {
        var userIds = new List<string> { "user-001", "user-002" };
        var created = await _service.CreateAsync("Test Student", Grade.Middle3, userIds);
        var retrieved = await _service.GetByIdAsync(created.Id);

        Assert.NotNull(retrieved);
        Assert.Equal(created.Id, retrieved.Id);
        Assert.Equal("Test Student", retrieved.Name);
        Assert.Equal(2, retrieved.UserIds.Count);
        Assert.Contains("user-001", retrieved.UserIds);
        Assert.Contains("user-002", retrieved.UserIds);
    }

    [Fact]
    public async Task GetByIdAsync_NonExistentId_ReturnsNull()
    {
        var result = await _service.GetByIdAsync(Guid.NewGuid());

        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateAsync_ExistingProfile_UpdatesSuccessfully()
    {
        var userIds = new List<string> { "user-001" };
        var created = await _service.CreateAsync("Test Student", Grade.Middle3, userIds);
        var success = await _service.UpdateAsync(created.Id, "Updated Name", Grade.High1);

        Assert.True(success);
        var updated = await _service.GetByIdAsync(created.Id);
        Assert.NotNull(updated);
        Assert.Equal("Updated Name", updated.Name);
        Assert.Equal(Grade.High1, updated.Grade);
    }

    [Fact]
    public async Task UpdateAsync_WithUserIds_ReplacesMappings()
    {
        var userIds = new List<string> { "user-001" };
        var created = await _service.CreateAsync("Test Student", Grade.Middle3, userIds);

        var newUserIds = new List<string> { "user-002", "user-003" };
        var success = await _service.UpdateAsync(created.Id, "Updated Name", Grade.High1, newUserIds);

        Assert.True(success);
        var updated = await _service.GetByIdAsync(created.Id);
        Assert.NotNull(updated);
        Assert.Equal(2, updated.UserIds.Count);
        Assert.Contains("user-002", updated.UserIds);
        Assert.Contains("user-003", updated.UserIds);
        Assert.DoesNotContain("user-001", updated.UserIds);
    }

    [Fact]
    public async Task UpdateAsync_WithoutUserIds_PreservesExistingMappings()
    {
        var userIds = new List<string> { "user-001" };
        var created = await _service.CreateAsync("Test Student", Grade.Middle3, userIds);

        var success = await _service.UpdateAsync(created.Id, "Updated Name", Grade.High1);

        Assert.True(success);
        var updated = await _service.GetByIdAsync(created.Id);
        Assert.NotNull(updated);
        Assert.Contains("user-001", updated.UserIds);
    }

    [Fact]
    public async Task UpdateAsync_NonExistentProfile_ReturnsFalse()
    {
        var success = await _service.UpdateAsync(Guid.NewGuid(), "Name", Grade.Middle3);

        Assert.False(success);
    }
}
