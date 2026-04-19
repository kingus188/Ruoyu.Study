using System;
using System.Threading.Tasks;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public class StudentProfileDomainServiceTests : TestBase
{
    private readonly StudentProfileDomainService _service;

    public StudentProfileDomainServiceTests()
    {
        _service = new StudentProfileDomainService(_profileRepository, _unitOfWork);
    }

    [Fact]
    public async Task CreateAsync_ValidData_CreatesProfile()
    {
        var profile = await _service.CreateAsync("Test Student", 9, 95);

        Assert.NotEqual(Guid.Empty, profile.Id);
        Assert.Equal("Test Student", profile.Name);
        Assert.Equal(9, profile.Grade);
        Assert.Equal(95, profile.CurrentScore);
        Assert.Equal((int)StudentLevel.Medium, profile.Level);
    }

    [Fact]
    public async Task GetByIdAsync_ExistingId_ReturnsProfile()
    {
        var created = await _service.CreateAsync("Test Student", 9, 95);
        var retrieved = await _service.GetByIdAsync(created.Id);

        Assert.NotNull(retrieved);
        Assert.Equal(created.Id, retrieved.Id);
        Assert.Equal("Test Student", retrieved.Name);
    }

    [Fact]
    public async Task UpdateAsync_ExistingProfile_UpdatesSuccessfully()
    {
        var created = await _service.CreateAsync("Test Student", 9, 95);
        var success = await _service.UpdateAsync(created.Id, "Updated Name", 10, 125);

        Assert.True(success);
        var updated = await _service.GetByIdAsync(created.Id);
        Assert.NotNull(updated);
        Assert.Equal("Updated Name", updated.Name);
        Assert.Equal(10, updated.Grade);
        Assert.Equal(125, updated.CurrentScore);
        Assert.Equal((int)StudentLevel.High, updated.Level);
    }

    [Fact]
    public void CalculateLevel_ScoreBelow90_ReturnsLow()
    {
        Assert.Equal(StudentLevel.Low, StudentProfileDomainService.CalculateLevel(85));
    }

    [Fact]
    public void CalculateLevel_ScoreBetween90And120_ReturnsMedium()
    {
        Assert.Equal(StudentLevel.Medium, StudentProfileDomainService.CalculateLevel(100));
    }

    [Fact]
    public void CalculateLevel_ScoreAbove120_ReturnsHigh()
    {
        Assert.Equal(StudentLevel.High, StudentProfileDomainService.CalculateLevel(130));
    }
}
