using System;
using System.Threading.Tasks;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public class CheckInDomainServiceTests : TestBase
{
    private readonly CheckInDomainService _service;

    public CheckInDomainServiceTests()
    {
        _service = new CheckInDomainService(_checkInRepository, _unitOfWork);
    }

    [Fact]
    public async Task CreateDailyCheckInAsync_FirstTime_CreatesCheckInWithItems()
    {
        var checkIn = await _service.CreateDailyCheckInAsync("student-1");

        Assert.NotNull(checkIn);
        Assert.Equal("student-1", checkIn.StudentId);
        Assert.False(checkIn.IsCompleted);

        var (ci, items) = await _service.GetCheckInDetailAsync(checkIn.Id);
        Assert.NotNull(ci);
        Assert.Equal(3, items.Count);
    }

    [Fact]
    public async Task CreateDailyCheckInAsync_SameDay_ReturnsExistingCheckIn()
    {
        var first = await _service.CreateDailyCheckInAsync("student-1");
        var second = await _service.CreateDailyCheckInAsync("student-1");

        Assert.Equal(first.Id, second.Id);
    }

    [Fact]
    public async Task CompleteCheckInAsync_CompletesItemAndCheckIn()
    {
        var checkIn = await _service.CreateDailyCheckInAsync("student-1");
        var (ci, items) = await _service.GetCheckInDetailAsync(checkIn.Id);

        foreach (var item in items)
        {
            var result = await _service.CompleteCheckInAsync(checkIn.Id, item.Id);
            Assert.True(result);
        }

        var (updatedCi, updatedItems) = await _service.GetCheckInDetailAsync(checkIn.Id);
        Assert.True(updatedCi.IsCompleted);
    }

    [Fact]
    public async Task GetTodayCheckInStatusAsync_NoCheckIn_ReturnsHasCheckInFalse()
    {
        var status = await _service.GetTodayCheckInStatusAsync("student-1");

        Assert.False(status.HasCheckIn);
    }

    [Fact]
    public async Task GetTodayCheckInStatusAsync_ExistingCheckIn_ReturnsStatus()
    {
        await _service.CreateDailyCheckInAsync("student-1");
        var status = await _service.GetTodayCheckInStatusAsync("student-1");

        Assert.True(status.HasCheckIn);
        Assert.False(status.IsCompleted);
        Assert.Equal(0, status.CompletedItems);
        Assert.Equal(3, status.TotalItems);
    }

    [Fact]
    public async Task GetConsecutiveDaysAsync_NoCheckIns_ReturnsZeros()
    {
        var (consecutive, total, longest) = await _service.GetConsecutiveDaysAsync("student-1");

        Assert.Equal(0, consecutive);
        Assert.Equal(0, total);
        Assert.Equal(0, longest);
    }
}
