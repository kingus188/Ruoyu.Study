using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Homework.Domain.Models;
using Ruoyu.Study.Homework.Domain.Repositories;

namespace Ruoyu.Study.Homework.Domain.Services;

public class HomeworkValidationException : Exception
{
    public HomeworkValidationException(string message) : base(message) { }
}

public class HomeworkDomainService
{
    private readonly IHomeworkRepository _homeworkRepository;
    private readonly IHomeworkDetailRepository _homeworkDetailRepository;
    private readonly IHomeworkProcessLogRepository _processLogRepository;
    private readonly IHomeworkDailySubmissionRepository _dailySubmissionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<HomeworkDomainService> _logger;

    public HomeworkDomainService(
        IHomeworkRepository homeworkRepository,
        IHomeworkDetailRepository homeworkDetailRepository,
        IHomeworkProcessLogRepository processLogRepository,
        IHomeworkDailySubmissionRepository dailySubmissionRepository,
        IUnitOfWork unitOfWork,
        ILogger<HomeworkDomainService> logger)
    {
        _homeworkRepository = homeworkRepository;
        _homeworkDetailRepository = homeworkDetailRepository;
        _processLogRepository = processLogRepository;
        _dailySubmissionRepository = dailySubmissionRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<(HomeworkModel homework, HomeworkDetailModel detail)> CreateHomeworkAsync(
        HomeworkModel homework, List<string>? imagePaths, string? comments)
    {
        ValidateHomeworkData(homework, imagePaths, comments, "作业");

        homework.Id = Guid.NewGuid();
        homework.CreatedAt = DateTimeOffset.UtcNow;
        homework.Status = (int)HomeworkStatus.Pending;

        await _homeworkRepository.AddAsync(homework);

        var detail = new HomeworkDetailModel
        {
            Id = Guid.NewGuid(),
            HomeworkId = homework.Id,
            Comments = comments,
            ImagePaths = imagePaths ?? new List<string>()
        };
        await _homeworkDetailRepository.AddAsync(detail);

        var processLog = new HomeworkProcessLogModel
        {
            Id = Guid.NewGuid(),
            HomeworkId = homework.Id,
            Action = (int)ProcessAction.Created,
            Details = "Homework created",
            CreatedAt = DateTimeOffset.UtcNow
        };
        await _processLogRepository.AddAsync(processLog);

        await _unitOfWork.SaveChangesAsync();

        return (homework, detail);
    }

    public async Task<(HomeworkModel? homework, HomeworkDetailModel? detail)> GetHomeworkAsync(Guid id)
    {
        var homework = await _homeworkRepository.GetByIdAsync(id);
        if (homework == null) return (null, null);

        var detail = await _homeworkDetailRepository.GetByHomeworkIdAsync(id);
        return (homework, detail);
    }

    public async Task<bool> DeleteHomeworkAsync(Guid id)
    {
        var homework = await _homeworkRepository.GetByIdAsync(id);
        if (homework == null) return false;

        if (homework.Status != (int)HomeworkStatus.Pending) return false;

        await _processLogRepository.RemoveByHomeworkIdAsync(id);
        await _homeworkDetailRepository.DeleteByHomeworkIdAsync(id);
        _homeworkRepository.Remove(homework);
        await _unitOfWork.SaveChangesAsync();

        return true;
    }

    public async Task<bool> UpdateHomeworkAsync(
        Guid id, Action<HomeworkModel> updateHomeworkAction,
        Action<HomeworkDetailModel>? updateDetailAction = null)
    {
        var homework = await _homeworkRepository.GetByIdAsync(id);
        if (homework == null) return false;

        var detail = await _homeworkDetailRepository.GetByHomeworkIdAsync(id);

        if (detail != null && updateDetailAction != null)
        {
            updateDetailAction(detail);
            await _homeworkDetailRepository.UpdateAsync(detail);
        }

        updateHomeworkAction(homework);
        homework.UpdatedAt = DateTimeOffset.UtcNow;
        await _homeworkRepository.UpdateAsync(homework);
        await _unitOfWork.SaveChangesAsync();
        return true;
    }

    public async Task<bool> SubmitHomeworkAsync(Guid homeworkId, string studentId,
        List<string>? imagePaths, string? comments)
    {
        var homework = await _homeworkRepository.GetByIdAsync(homeworkId);
        if (homework == null) return false;
        if (homework.StudentId != studentId) return false;

        homework.Status = (int)HomeworkStatus.Submitted;
        homework.UpdatedAt = DateTimeOffset.UtcNow;

        var detail = await _homeworkDetailRepository.GetByHomeworkIdAsync(homeworkId);
        if (detail != null)
        {
            if (imagePaths != null && imagePaths.Count > 0)
            {
                detail.ImagePaths.AddRange(imagePaths);
            }
            if (!string.IsNullOrEmpty(comments))
            {
                detail.Comments = comments;
            }
            await _homeworkDetailRepository.UpdateAsync(detail);
        }

        var processLog = new HomeworkProcessLogModel
        {
            Id = Guid.NewGuid(),
            HomeworkId = homeworkId,
            Action = (int)ProcessAction.Submitted,
            Details = "Homework submitted",
            CreatedAt = DateTimeOffset.UtcNow
        };
        await _processLogRepository.AddAsync(processLog);

        await _homeworkRepository.UpdateAsync(homework);
        await _unitOfWork.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ReviewHomeworkAsync(Guid homeworkId, string reviewerId,
        string? reviewComments, int score)
    {
        var homework = await _homeworkRepository.GetByIdAsync(homeworkId);
        if (homework == null) return false;

        homework.Status = (int)HomeworkStatus.Reviewed;
        homework.UpdatedAt = DateTimeOffset.UtcNow;

        var processLog = new HomeworkProcessLogModel
        {
            Id = Guid.NewGuid(),
            HomeworkId = homeworkId,
            Action = (int)ProcessAction.Reviewed,
            Details = $"Homework reviewed by {reviewerId}. Score: {score}. Comments: {reviewComments}",
            CreatedAt = DateTimeOffset.UtcNow
        };
        await _processLogRepository.AddAsync(processLog);

        await _homeworkRepository.UpdateAsync(homework);
        await _unitOfWork.SaveChangesAsync();
        return true;
    }

    public async Task<(List<HomeworkModel> Items, int TotalCount)> GetHomeworkListAsync(
        string studentId, int subject, int status, int page, int size)
    {
        if (page <= 0) page = 1;
        if (size <= 0) size = 10;
        if (size > 100) size = 100;

        return await _homeworkRepository.GetListAsync(studentId, subject, status, page, size);
    }

    public async Task<bool> LogHomeworkProcessAsync(Guid homeworkId, string studentId,
        ProcessAction action, string details)
    {
        var homework = await _homeworkRepository.GetByIdAsync(homeworkId);
        if (homework == null) return false;

        var processLog = new HomeworkProcessLogModel
        {
            Id = Guid.NewGuid(),
            HomeworkId = homeworkId,
            Action = (int)action,
            Details = details,
            CreatedAt = DateTimeOffset.UtcNow
        };
        await _processLogRepository.AddAsync(processLog);
        await _unitOfWork.SaveChangesAsync();
        return true;
    }

    public async Task<List<HomeworkProcessLogModel>> GetHomeworkProcessHistoryAsync(Guid homeworkId)
    {
        return await _processLogRepository.GetByHomeworkIdAsync(homeworkId);
    }

    #region PeriodicCheckIn

    public async Task<List<Guid>> CreatePeriodicTaskAsync(
        List<string> studentIds, Guid teacherId, int subject,
        string? title, int periodDays, DateOnly startDate)
    {
        if (studentIds == null || studentIds.Count == 0)
            throw new HomeworkValidationException("Student IDs cannot be empty");

        if (periodDays <= 0)
            throw new HomeworkValidationException("Period days must be positive");

        if (startDate == default)
            throw new HomeworkValidationException("Start date is invalid");

        if (subject < 0 || subject > 9)
            throw new HomeworkValidationException("Subject value invalid (valid: 0-9)");

        var homeworkIds = new List<Guid>();

        foreach (var studentId in studentIds)
        {
            var homework = new HomeworkModel
            {
                Id = Guid.NewGuid(),
                StudentId = studentId,
                Subject = subject,
                Title = title,
                Status = (int)HomeworkStatus.Pending,
                HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
                PeriodDays = periodDays,
                StartDate = startDate,
                TeacherId = teacherId,
                CreatedAt = DateTimeOffset.UtcNow
            };

            await _homeworkRepository.AddAsync(homework);
            homeworkIds.Add(homework.Id);

            _logger.LogInformation(
                "PeriodicCheckIn homework created: Id={HomeworkId}, Student={StudentId}, Teacher={TeacherId}, Days={PeriodDays}",
                homework.Id, studentId, teacherId, periodDays);
        }

        await _unitOfWork.SaveChangesAsync();
        return homeworkIds;
    }

    public async Task<CalendarViewModel> GetCalendarAsync(Guid homeworkId, Guid studentId)
    {
        var homework = await _homeworkRepository.GetByIdAsync(homeworkId);
        if (homework == null)
            throw new HomeworkValidationException("Homework not found");

        if (homework.HomeworkType != HomeworkTypeConstants.PeriodicCheckIn)
            throw new HomeworkValidationException("Homework is not PeriodicCheckIn type");

        var submissions = await _dailySubmissionRepository.GetByHomeworkAndStudentAsync(homeworkId, studentId);
        var submissionMap = submissions.ToDictionary(s => s.SubDate);

        var startDate = homework.StartDate ?? DateOnly.FromDateTime(DateTimeOffset.UtcNow.Date);
        var periodDays = homework.PeriodDays ?? 0;
        var windowEnd = startDate.AddDays(periodDays - 1);

        var entries = new List<CalendarDayEntry>();
        for (var date = startDate; date <= windowEnd; date = date.AddDays(1))
        {
            var entry = new CalendarDayEntry { Date = date };

            if (submissionMap.TryGetValue(date, out var sub))
            {
                entry.Status = sub.Status;
                entry.ImageCount = sub.ImagePaths.Count;
            }
            else
            {
                entry.Status = SubmissionStatusConstants.Absent;
                entry.ImageCount = 0;
            }

            entries.Add(entry);
        }

        return new CalendarViewModel
        {
            RequiredDays = periodDays,
            WindowStart = startDate,
            WindowEnd = windowEnd,
            Submissions = entries
        };
    }

    public async Task<HomeworkDailySubmissionModel> DailySubmitAsync(
        Guid homeworkId, Guid studentId, DateOnly subDate, List<string> imagePaths, int timezoneOffsetMinutes)
    {
        var homework = await _homeworkRepository.GetByIdAsync(homeworkId);
        if (homework == null)
            throw new HomeworkValidationException("Homework not found");

        if (homework.HomeworkType != HomeworkTypeConstants.PeriodicCheckIn)
            throw new HomeworkValidationException("Homework is not PeriodicCheckIn type");

        if (homework.StudentId != studentId.ToString())
            throw new HomeworkValidationException("Student is not the owner of this homework");

        var startDate = homework.StartDate ?? DateOnly.FromDateTime(DateTimeOffset.UtcNow.Date);
        var periodDays = homework.PeriodDays ?? 0;
        var windowEnd = startDate.AddDays(periodDays - 1);

        if (subDate < startDate || subDate > windowEnd)
            throw new HomeworkValidationException("Submission date is out of task range");

        // Validate subDate equals today in user's local timezone.
        // timezoneOffsetMinutes: minutes to add to UTC to get local time (positive east of UTC).
        var userLocalNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(timezoneOffsetMinutes));
        var userToday = DateOnly.FromDateTime(userLocalNow.Date);
        if (subDate != userToday)
            throw new HomeworkValidationException("Can only submit for today");

        var existing = await _dailySubmissionRepository.GetAsync(homeworkId, studentId, subDate);

        if (existing != null)
        {
            // Idempotent upsert: overwrite image_paths and update timestamp
            existing.ImagePaths = imagePaths;
            existing.SubmittedAt = DateTimeOffset.UtcNow;
            existing.Status = SubmissionStatusConstants.Submitted;
            await _dailySubmissionRepository.UpdateAsync(existing);
            await _unitOfWork.SaveChangesAsync();

            _logger.LogInformation(
                "DailySubmit upsert: Homework={HomeworkId}, Student={StudentId}, Date={SubDate}",
                homeworkId, studentId, subDate);
            return existing;
        }

        var submission = new HomeworkDailySubmissionModel
        {
            Id = Guid.NewGuid(),
            HomeworkId = homeworkId,
            StudentId = studentId,
            SubDate = subDate,
            ImagePaths = imagePaths,
            Status = SubmissionStatusConstants.Submitted,
            SubmittedAt = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await _dailySubmissionRepository.AddAsync(submission);

        // Update homework status to Submitted on first daily submit
        if (homework.Status == (int)HomeworkStatus.Pending)
        {
            homework.Status = (int)HomeworkStatus.Submitted;
            homework.UpdatedAt = DateTimeOffset.UtcNow;
            await _homeworkRepository.UpdateAsync(homework);
        }

        await _unitOfWork.SaveChangesAsync();

        _logger.LogInformation(
            "DailySubmit created: Homework={HomeworkId}, Student={StudentId}, Date={SubDate}",
            homeworkId, studentId, subDate);
        return submission;
    }

    public async Task<List<StudentProgressModel>> GetStudentsProgressAsync(Guid homeworkId)
    {
        var homework = await _homeworkRepository.GetByIdAsync(homeworkId);
        if (homework == null)
            throw new HomeworkValidationException("Homework not found");

        if (homework.HomeworkType != HomeworkTypeConstants.PeriodicCheckIn)
            throw new HomeworkValidationException("Homework is not PeriodicCheckIn type");

        // ADR-002 D1: PeriodicCheckIn 给每个学生建一行 homework，教师期望看到该批次全部学生进度。
        // 通过 teacher_id + title + start_date + period_days 定位 sibling homework rows。
        var siblings = await _homeworkRepository.GetSiblingsByTaskConfigAsync(homework);
        var siblingHomeworkIds = siblings.Select(h => h.Id).ToList();

        var submissions = await _dailySubmissionRepository.GetByHomeworkIdsAsync(siblingHomeworkIds);
        var submissionsByStudent = submissions.ToLookup(s => s.StudentId);

        var periodDays = homework.PeriodDays ?? 0;
        var result = new List<StudentProgressModel>();

        foreach (var sibling in siblings)
        {
            if (!Guid.TryParse(sibling.StudentId, out var studentGuid))
                continue;

            var studentSubmissions = submissionsByStudent[studentGuid].ToList();
            var actualDays = studentSubmissions.Count(s => s.Status == SubmissionStatusConstants.Submitted);
            var completionRate = periodDays > 0 ? (double)actualDays / periodDays : 0;

            result.Add(new StudentProgressModel
            {
                StudentId = sibling.StudentId,
                ActualDays = actualDays,
                RequiredDays = periodDays,
                CompletionRate = Math.Round(completionRate, 4),
                LastSubmittedOn = studentSubmissions
                    .Where(s => s.Status == SubmissionStatusConstants.Submitted && s.SubmittedAt.HasValue)
                    .OrderByDescending(s => s.SubDate)
                    .Select(s => s.SubDate)
                    .FirstOrDefault()
            });
        }

        return result;
    }

    #endregion

    private static void ValidateHomeworkData(HomeworkModel homework,
        List<string>? imagePaths, string? comments, string prefix)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(homework.StudentId))
            errors.Add($"{prefix}缺少学生ID");

        if (homework.Subject < 0 || homework.Subject > 9)
            errors.Add($"{prefix}学科值无效（有效范围：0-9）");

        // Fix: Normal 类型作业（教师创建任务）不强制 images/comments。
        // 仅 PeriodicCheckIn 类型需要图片（学生每日打卡提交图片）。
        // Normal 类型的图片/备注校验移至学生提交环节（SubmitHomeworkAsync）。
        var isNormal = string.IsNullOrEmpty(homework.HomeworkType)
                       || homework.HomeworkType == HomeworkTypeConstants.Normal;

        if (!isNormal)
        {
            var hasImages = imagePaths != null && imagePaths.Count > 0;
            var hasComments = !string.IsNullOrWhiteSpace(comments);

            if (!hasImages && !hasComments)
                errors.Add($"{prefix}作业图片和备注不能同时为空，至少需要提供一项");

            if (hasImages && imagePaths!.Count > 9)
                errors.Add($"{prefix}作业图片不能超过9张");
        }
        else
        {
            // Normal 类型仅校验图片数量上限（如提供了图片）
            if (imagePaths != null && imagePaths.Count > 9)
                errors.Add($"{prefix}作业图片不能超过9张");
        }

        if (errors.Count > 0)
            throw new HomeworkValidationException(string.Join("; ", errors));
    }
}
