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
    public async Task CreateDailyCheckInAsync_WithDate_CreatesCheckInForDate()
    {
        var date = new DateTime(2026, 4, 26);
        var checkIn = await _service.CreateDailyCheckInAsync("student-1", date);

        Assert.Equal("2026-04-26", checkIn.Date);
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
        Assert.NotNull(updatedCi);
        Assert.True(updatedCi!.IsCompleted);
    }

    [Fact]
    public async Task CompleteCheckInAsync_PartialCompletion_DoesNotCompleteCheckIn()
    {
        var checkIn = await _service.CreateDailyCheckInAsync("student-1");
        var (ci, items) = await _service.GetCheckInDetailAsync(checkIn.Id);

        await _service.CompleteCheckInAsync(checkIn.Id, items[0].Id);

        var (updatedCi, _) = await _service.GetCheckInDetailAsync(checkIn.Id);
        Assert.NotNull(updatedCi);
        Assert.False(updatedCi!.IsCompleted);
    }

    [Fact]
    public async Task CompleteCheckInAsync_InvalidItemId_ReturnsFalse()
    {
        var checkIn = await _service.CreateDailyCheckInAsync("student-1");

        var result = await _service.CompleteCheckInAsync(checkIn.Id, Guid.NewGuid());

        Assert.False(result);
    }

    [Fact]
    public async Task CompleteCheckInAsync_ItemFromDifferentCheckIn_ReturnsFalse()
    {
        var checkIn1 = await _service.CreateDailyCheckInAsync("student-1");
        var checkIn2 = await _service.CreateDailyCheckInAsync("student-2");
        var (_, items2) = await _service.GetCheckInDetailAsync(checkIn2.Id);

        var result = await _service.CompleteCheckInAsync(checkIn1.Id, items2[0].Id);

        Assert.False(result);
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

    [Fact]
    public async Task GetCheckInCalendarAsync_ReturnsAllDaysInMonth()
    {
        var days = await _service.GetCheckInCalendarAsync("student-1", 2026, 4);

        Assert.Equal(30, days.Count);
    }

    [Fact]
    public async Task GetCheckInCalendarAsync_WithCheckIns_MarksDaysCorrectly()
    {
        var date = new DateTime(2026, 4, 15);
        var checkIn = await _service.CreateDailyCheckInAsync("student-1", date);
        var (ci, items) = await _service.GetCheckInDetailAsync(checkIn.Id);
        foreach (var item in items)
        {
            await _service.CompleteCheckInAsync(checkIn.Id, item.Id);
        }

        var days = await _service.GetCheckInCalendarAsync("student-1", 2026, 4);

        var day15 = days.Find(d => d.Date == "2026-04-15");
        Assert.NotNull(day15);
        Assert.True(day15.IsCheckedIn);
        Assert.True(day15.IsCompleted);
        Assert.Equal(3, day15.CompletedItems);
        Assert.Equal(3, day15.TotalItems);
    }

    [Fact]
    public async Task GetCheckInCalendarAsync_NoCheckIns_AllDaysUnchecked()
    {
        var days = await _service.GetCheckInCalendarAsync("student-1", 2026, 4);

        Assert.All(days, d => Assert.False(d.IsCheckedIn));
    }

    [Fact]
    public async Task GetCheckInDetailAsync_NonExistentId_ReturnsNullCheckIn()
    {
        var (checkIn, items) = await _service.GetCheckInDetailAsync(Guid.NewGuid());

        Assert.Null(checkIn);
        Assert.Empty(items);
    }
}
