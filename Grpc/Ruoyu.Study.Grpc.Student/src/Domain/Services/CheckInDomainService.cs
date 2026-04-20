using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Domain.Services;

public class CheckInDomainService
{
    private readonly ICheckInRepository _repository;
    private readonly IUnitOfWork _unitOfWork;

    public CheckInDomainService(ICheckInRepository repository, IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<CheckInModel> CreateDailyCheckInAsync(string studentId, DateTime? date = null)
    {
        var checkDate = date?.Date ?? DateTime.UtcNow.Date;
        var checkDateStr = checkDate.ToString("yyyy-MM-dd");

        var exist = await _repository.GetByStudentAndDateAsync(studentId, checkDateStr);
        if (exist != null) return exist;

        var checkIn = new CheckInModel
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            Date = checkDateStr,
            IsCompleted = false,
            CreatedAt = DateTime.UtcNow
        };

        await _repository.AddAsync(checkIn);

        var items = new List<CheckInItemModel>
        {
            new() { Id = Guid.NewGuid(), CheckInId = checkIn.Id, Type = (int)CheckInItemType.Spelling, IsCompleted = false },
            new() { Id = Guid.NewGuid(), CheckInId = checkIn.Id, Type = (int)CheckInItemType.Meaning, IsCompleted = false },
            new() { Id = Guid.NewGuid(), CheckInId = checkIn.Id, Type = (int)CheckInItemType.Recitation, IsCompleted = false }
        };

        await _repository.AddRangeAsync(items);
        await _unitOfWork.SaveChangesAsync();

        return checkIn;
    }

    public async Task<bool> CompleteCheckInAsync(Guid checkInId, Guid itemId)
    {
        var item = await _repository.GetItemByIdAsync(itemId);
        if (item == null || item.CheckInId != checkInId) return false;

        item.IsCompleted = true;
        item.CompletedAt = DateTime.UtcNow;
        await _repository.UpdateItemAsync(item);
        await _unitOfWork.SaveChangesAsync();

        var uncompletedCount = await _repository.GetUncompletedItemCountAsync(checkInId);
        if (uncompletedCount == 0)
        {
            var checkIn = await _repository.GetByIdAsync(checkInId);
            if (checkIn != null)
            {
                checkIn.IsCompleted = true;
                await _repository.UpdateAsync(checkIn);
                await _unitOfWork.SaveChangesAsync();
            }
        }

        return true;
    }

    public async Task<(int consecutiveDays, int totalCheckIns, int longestStreak)> GetConsecutiveDaysAsync(string studentId)
    {
        var checkIns = await _repository.GetCompletedByStudentAsync(studentId);
        if (!checkIns.Any()) return (0, 0, 0);

        var totalCheckIns = checkIns.Count;
        var dates = checkIns.Select(c => DateTime.Parse(c.Date)).OrderByDescending(d => d).ToList();

        int consecutiveDays = 0;
        var today = DateTime.UtcNow.Date;
        var yesterday = today.AddDays(-1);

        if (dates.First().Date == today || dates.First().Date == yesterday)
        {
            consecutiveDays = 1;
            for (int i = 1; i < dates.Count; i++)
            {
                if (dates[i].Date == dates[i - 1].Date.AddDays(-1))
                    consecutiveDays++;
                else
                    break;
            }
        }

        int longestStreak = 1;
        int currentStreak = 1;
        var sortedDates = dates.OrderBy(d => d).ToList();
        for (int i = 1; i < sortedDates.Count; i++)
        {
            if (sortedDates[i].Date == sortedDates[i - 1].Date.AddDays(1))
            {
                currentStreak++;
                longestStreak = Math.Max(longestStreak, currentStreak);
            }
            else
            {
                currentStreak = 1;
            }
        }

        return (consecutiveDays, totalCheckIns, longestStreak);
    }

    public async Task<List<CheckInDayInfo>> GetCheckInCalendarAsync(string studentId, int year, int month)
    {
        var startDate = new DateTime(year, month, 1).ToString("yyyy-MM-dd");
        var endDate = new DateTime(year, month, DateTime.DaysInMonth(year, month)).ToString("yyyy-MM-dd");

        var checkIns = await _repository.GetByStudentMonthAsync(studentId, startDate, endDate);
        var checkInDict = checkIns.ToDictionary(c => c.Date);

        var checkInIds = checkIns.Select(c => c.Id).ToList();
        var items = checkInIds.Any()
            ? await _repository.GetItemsByCheckInIdsAsync(checkInIds)
            : new List<CheckInItemModel>();
        var itemsByCheckIn = items.GroupBy(i => i.CheckInId).ToDictionary(g => g.Key, g => g.ToList());

        var result = new List<CheckInDayInfo>();
        var daysInMonth = DateTime.DaysInMonth(year, month);

        for (int day = 1; day <= daysInMonth; day++)
        {
            var dateStr = new DateTime(year, month, day).ToString("yyyy-MM-dd");
            var info = new CheckInDayInfo { Date = dateStr };

            if (checkInDict.TryGetValue(dateStr, out var checkIn))
            {
                info.IsCheckedIn = true;
                info.IsCompleted = checkIn.IsCompleted;

                if (itemsByCheckIn.TryGetValue(checkIn.Id, out var dayItems))
                {
                    info.CompletedItems = dayItems.Count(i => i.IsCompleted);
                    info.TotalItems = dayItems.Count;
                }
            }

            result.Add(info);
        }

        return result;
    }

    public async Task<TodayCheckInStatus> GetTodayCheckInStatusAsync(string studentId)
    {
        var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var checkIn = await _repository.GetByStudentAndDateAsync(studentId, today);
        if (checkIn == null) return new TodayCheckInStatus { HasCheckIn = false };

        var items = await _repository.GetItemsByCheckInIdAsync(checkIn.Id);

        return new TodayCheckInStatus
        {
            HasCheckIn = true,
            CheckInId = checkIn.Id,
            IsCompleted = checkIn.IsCompleted,
            CompletedItems = items.Count(i => i.IsCompleted),
            TotalItems = items.Count
        };
    }

    public async Task<(CheckInModel? checkIn, List<CheckInItemModel> items)> GetCheckInDetailAsync(Guid checkInId)
    {
        var checkIn = await _repository.GetByIdAsync(checkInId);
        if (checkIn == null) return (null, new List<CheckInItemModel>());

        var items = await _repository.GetItemsByCheckInIdAsync(checkInId);
        return (checkIn, items);
    }
}

public class CheckInDayInfo
{
    public string Date { get; set; } = string.Empty;
    public bool IsCheckedIn { get; set; }
    public bool IsCompleted { get; set; }
    public int CompletedItems { get; set; }
    public int TotalItems { get; set; }
}

public class TodayCheckInStatus
{
    public bool HasCheckIn { get; set; }
    public Guid CheckInId { get; set; }
    public bool IsCompleted { get; set; }
    public int CompletedItems { get; set; }
    public int TotalItems { get; set; }
}
