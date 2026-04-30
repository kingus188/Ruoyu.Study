using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public class StudentUserMappingDomainServiceTests : TestBase
{
    private readonly StudentUserMappingDomainService _service;
    private readonly StudentProfileDomainService _profileService;

    public StudentUserMappingDomainServiceTests()
    {
        _service = new StudentUserMappingDomainService(_mappingRepository, _profileRepository, _unitOfWork);
        _profileService = new StudentProfileDomainService(_profileRepository, _mappingRepository, _unitOfWork);
    }

    private async Task<Guid> CreateTestProfileAsync()
    {
        var profile = await _profileService.CreateAsync("Test Student", Grade.Middle3, new List<string> { "user-001" });
        return profile.Id;
    }

    [Fact]
    public async Task LinkUserAsync_ValidStudent_LinksUser()
    {
        var studentId = await CreateTestProfileAsync();
        var result = await _service.LinkUserAsync(studentId, "user-002");

        Assert.True(result);
        var userIds = await _service.GetUserIdsByStudentIdAsync(studentId);
        Assert.Contains("user-002", userIds);
    }

    [Fact]
    public async Task LinkUserAsync_DuplicateLink_ReturnsTrue()
    {
        var studentId = await CreateTestProfileAsync();
        var result = await _service.LinkUserAsync(studentId, "user-001");

        Assert.True(result);
    }

    [Fact]
    public async Task LinkUserAsync_NonExistentStudent_ReturnsFalse()
    {
        var result = await _service.LinkUserAsync(Guid.NewGuid(), "user-001");
        Assert.False(result);
    }

    [Fact]
    public async Task UnlinkUserAsync_WithMultipleUsers_UnlinksSuccessfully()
    {
        var studentId = await CreateTestProfileAsync();
        await _service.LinkUserAsync(studentId, "user-002");

        var result = await _service.UnlinkUserAsync(studentId, "user-002");

        Assert.True(result);
        var userIds = await _service.GetUserIdsByStudentIdAsync(studentId);
        Assert.DoesNotContain("user-002", userIds);
        Assert.Contains("user-001", userIds);
    }

    [Fact]
    public async Task UnlinkUserAsync_LastUser_ReturnsFalse()
    {
        var studentId = await CreateTestProfileAsync();

        var result = await _service.UnlinkUserAsync(studentId, "user-001");

        Assert.False(result);
    }

    [Fact]
    public async Task UnlinkUserAsync_NonExistentMapping_ReturnsFalse()
    {
        var studentId = await CreateTestProfileAsync();

        var result = await _service.UnlinkUserAsync(studentId, "user-999");

        Assert.False(result);
    }

    [Fact]
    public async Task GetUserIdsByStudentIdAsync_ReturnsAllUserIds()
    {
        var studentId = await CreateTestProfileAsync();
        await _service.LinkUserAsync(studentId, "user-002");

        var userIds = await _service.GetUserIdsByStudentIdAsync(studentId);

        Assert.Equal(2, userIds.Count);
        Assert.Contains("user-001", userIds);
        Assert.Contains("user-002", userIds);
    }

    [Fact]
    public async Task GetStudentsByUserIdAsync_ReturnsAllStudentProfiles()
    {
        var profile1 = await _profileService.CreateAsync("Student 1", Grade.Middle3, new List<string> { "user-001" });
        var profile2 = await _profileService.CreateAsync("Student 2", Grade.High1, new List<string> { "user-001" });

        var students = await _service.GetStudentsByUserIdAsync("user-001");

        Assert.Equal(2, students.Count);
        Assert.Contains(students, s => s.Id == profile1.Id);
        Assert.Contains(students, s => s.Id == profile2.Id);
    }

    [Fact]
    public async Task GetStudentsByUserIdAsync_NoMappings_ReturnsEmptyList()
    {
        var students = await _service.GetStudentsByUserIdAsync("user-999");

        Assert.Empty(students);
    }

    [Fact]
    public async Task GetStudentsByUserIdAsync_ReturnsProfilesWithUserIds()
    {
        await _profileService.CreateAsync("Student 1", Grade.Middle3, new List<string> { "user-001", "user-002" });

        var students = await _service.GetStudentsByUserIdAsync("user-001");

        Assert.Single(students);
        Assert.Equal(2, students[0].UserIds.Count);
    }
}
