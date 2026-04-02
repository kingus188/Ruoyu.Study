using Qz.Infra.Database.Condition;
using Ruoyu.Study.Student.Infra.Database;
using Ruoyu.Study.Student.Infra.Database.Entity;
using Ruoyu.Study.Student.Infra.Database.Table;

namespace Ruoyu.Study.Student.Domain;

/// <summary>
/// 打卡领域服务
/// </summary>
public static class CheckInService
{
    /// <summary>
    /// 创建每日打卡任务
    /// </summary>
    public static CheckInEntity CreateDailyCheckIn(StudentDbEngine dbEngine, string studentId, DateTime? date = null)
    {
        var checkDate = date?.Date ?? DateTime.UtcNow.Date;
        var checkDateStr = checkDate.ToString("yyyy-MM-dd");

        return dbEngine.Executor.Transaction(tran =>
        {
            // 检查是否已存在
            var where = new WhereConditions()
                .Add(CheckInTable.StudentId, studentId)
                .Add(CheckInTable.Date, checkDateStr);

            var exist = dbEngine.Select<CheckInEntity>(where, null, null, tran).FirstOrDefault();
            if (exist != null) return exist;

            // 创建打卡记录
            var checkIn = new CheckInEntity
            {
                Id = Guid.NewGuid().ToString(),
                StudentId = studentId,
                Date = checkDateStr,
                IsCompleted = false,
                CreatedAt = DateTime.UtcNow
            };

            dbEngine.Insert(checkIn, null, tran);

            // 创建打卡项目（单词拼写、中文意思、原文背诵）
            var items = new List<CheckInItemEntity>
            {
                new()
                {
                    Id = Guid.NewGuid().ToString(),
                    CheckInId = checkIn.Id,
                    Type = CheckInItemType.Spelling,
                    IsCompleted = false
                },
                new()
                {
                    Id = Guid.NewGuid().ToString(),
                    CheckInId = checkIn.Id,
                    Type = CheckInItemType.Meaning,
                    IsCompleted = false
                },
                new()
                {
                    Id = Guid.NewGuid().ToString(),
                    CheckInId = checkIn.Id,
                    Type = CheckInItemType.Recitation,
                    IsCompleted = false
                }
            };

            dbEngine.Insert(items, 10, tran);

            return checkIn;
        });
    }

    /// <summary>
    /// 记录打卡完成
    /// </summary>
    public static bool CompleteCheckIn(StudentDbEngine dbEngine, string checkInId, string itemId)
    {
        return dbEngine.Executor.Transaction(tran =>
        {
            // 更新打卡项目
            var item = dbEngine.SelectById<CheckInItemEntity>(itemId, null, tran);
            if (item == null || item.CheckInId != checkInId) return false;

            item.IsCompleted = true;
            item.CompletedAt = DateTime.UtcNow;
            dbEngine.Update(item, null, tran);

            // 检查是否全部完成
            var where = new WhereConditions()
                .Add(CheckInItemTable.CheckInId, checkInId)
                .Add(CheckInItemTable.IsCompleted, false);

            var hasUncompleted = dbEngine.Exist(CheckInItemTable.TableName, where, null, tran);
            if (!hasUncompleted)
            {
                var checkIn = dbEngine.SelectById<CheckInEntity>(checkInId, null, tran);
                if (checkIn != null)
                {
                    checkIn.IsCompleted = true;
                    dbEngine.Update(checkIn, null, tran);
                }
            }

            return true;
        });
    }

    /// <summary>
    /// 获取连续打卡天数
    /// </summary>
    public static (int consecutiveDays, int totalCheckIns, int longestStreak) GetConsecutiveDays(
        StudentDbEngine dbEngine, string studentId)
    {
        var where = new WhereConditions()
            .Add(CheckInTable.StudentId, studentId)
            .Add(CheckInTable.IsCompleted, true);

        var orderBy = new OrderByCondition(CheckInTable.Date, false);
        var checkIns = dbEngine.Select<CheckInEntity>(where, orderBy);

        if (!checkIns.Any()) return (0, 0, 0);

        var totalCheckIns = checkIns.Count;
        var dates = checkIns.Select(c => DateTime.Parse(c.Date)).OrderByDescending(d => d).ToList();

        // 计算当前连续天数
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

        // 计算最长连续天数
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

    /// <summary>
    /// 获取打卡日历
    /// </summary>
    public static List<CheckInDayInfo> GetCheckInCalendar(
        StudentDbEngine dbEngine, string studentId, int year, int month)
    {
        var startDate = new DateTime(year, month, 1).ToString("yyyy-MM-dd");
        var endDate = new DateTime(year, month, DateTime.DaysInMonth(year, month)).ToString("yyyy-MM-dd");

        var where = new WhereConditions()
            .Add(CheckInTable.StudentId, studentId)
            .Add(CheckInTable.Date, startDate, WhereOperator.GreaterEqual)
            .Add(CheckInTable.Date, endDate, WhereOperator.LessEqual);

        var checkIns = dbEngine.Select<CheckInEntity>(where);
        var checkInDict = checkIns.ToDictionary(c => c.Date);

        // 获取打卡项目详情
        var checkInIds = checkIns.Select(c => c.Id).ToList();
        var itemsWhere = new WhereConditions().In(CheckInItemTable.CheckInId, checkInIds);
        var items = dbEngine.Select<CheckInItemEntity>(itemsWhere);
        var itemsByCheckIn = items.GroupBy(i => i.CheckInId)
            .ToDictionary(g => g.Key, g => g.ToList());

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

    /// <summary>
    /// 获取今日打卡状态
    /// </summary>
    public static TodayCheckInStatus GetTodayCheckInStatus(StudentDbEngine dbEngine, string studentId)
    {
        var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var where = new WhereConditions()
            .Add(CheckInTable.StudentId, studentId)
            .Add(CheckInTable.Date, today);

        var checkIn = dbEngine.Select<CheckInEntity>(where).FirstOrDefault();
        if (checkIn == null)
        {
            return new TodayCheckInStatus { HasCheckIn = false };
        }

        var itemsWhere = new WhereConditions().Add(CheckInItemTable.CheckInId, checkIn.Id);
        var items = dbEngine.Select<CheckInItemEntity>(itemsWhere);

        return new TodayCheckInStatus
        {
            HasCheckIn = true,
            CheckInId = checkIn.Id,
            IsCompleted = checkIn.IsCompleted,
            CompletedItems = items.Count(i => i.IsCompleted),
            TotalItems = items.Count
        };
    }

    /// <summary>
    /// 获取打卡详情
    /// </summary>
    public static (CheckInEntity? checkIn, List<CheckInItemEntity> items) GetCheckInDetail(
        StudentDbEngine dbEngine, string checkInId)
    {
        var checkIn = dbEngine.SelectById<CheckInEntity>(checkInId);
        if (checkIn == null) return (null, new List<CheckInItemEntity>());

        var where = new WhereConditions().Add(CheckInItemTable.CheckInId, checkInId);
        var items = dbEngine.Select<CheckInItemEntity>(where);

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
    public string CheckInId { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public int CompletedItems { get; set; }
    public int TotalItems { get; set; }
}

public enum CheckInItemType
{
    Spelling = 0,
    Meaning = 1,
    Recitation = 2
}
