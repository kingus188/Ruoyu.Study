using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Homework.Domain.Models;
using Ruoyu.Study.Homework.Domain.Repositories;

namespace Ruoyu.Study.Homework.Domain.Services;

/// <summary>
/// Structured domain exception for Homework. Carries a stable <see cref="ErrorCode"/>
/// (HOMEWORK_* series, see 02-SPEC §3) so endpoints never need to parse <see cref="Exception.Message"/>
/// to decide the HTTP status code.
/// </summary>
public class HomeworkValidationException : Exception
{
    public string ErrorCode { get; }

    public HomeworkValidationException(string message)
        : base(message)
    {
        ErrorCode = "HOMEWORK_VALIDATION_ERROR";
    }

    public HomeworkValidationException(string errorCode, string message)
        : base(message)
    {
        ErrorCode = errorCode;
    }
}

public class HomeworkDomainService
{
    private const int MaxSubmissionImageCount = 9;
    private const int MaxHomeworkImageCount = 30;

    private readonly IHomeworkRepository _homeworkRepository;
    private readonly IHomeworkDetailRepository _homeworkDetailRepository;
    private readonly IHomeworkProcessLogRepository _processLogRepository;
    private readonly IHomeworkDailySubmissionRepository _dailySubmissionRepository;
    private readonly IHomeworkAnnotationRepository? _annotationRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<HomeworkDomainService> _logger;

    public HomeworkDomainService(
        IHomeworkRepository homeworkRepository,
        IHomeworkDetailRepository homeworkDetailRepository,
        IHomeworkProcessLogRepository processLogRepository,
        IHomeworkDailySubmissionRepository dailySubmissionRepository,
        IUnitOfWork unitOfWork,
        ILogger<HomeworkDomainService> logger)
        : this(homeworkRepository, homeworkDetailRepository, processLogRepository,
            dailySubmissionRepository, unitOfWork, logger, null)
    {
    }

    public HomeworkDomainService(
        IHomeworkRepository homeworkRepository,
        IHomeworkDetailRepository homeworkDetailRepository,
        IHomeworkProcessLogRepository processLogRepository,
        IHomeworkDailySubmissionRepository dailySubmissionRepository,
        IUnitOfWork unitOfWork,
        ILogger<HomeworkDomainService> logger,
        IHomeworkAnnotationRepository? annotationRepository)
    {
        _homeworkRepository = homeworkRepository;
        _homeworkDetailRepository = homeworkDetailRepository;
        _processLogRepository = processLogRepository;
        _dailySubmissionRepository = dailySubmissionRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _annotationRepository = annotationRepository;
    }

    public async Task<List<HomeworkAnnotationModel>> GetAnnotationsAsync(Guid homeworkId)
    {
        if (_annotationRepository == null) return new List<HomeworkAnnotationModel>();
        return await _annotationRepository.GetByHomeworkIdAsync(homeworkId);
    }

    public async Task<HomeworkAnnotationRevisionModel> SaveAnnotationRevisionAsync(
        Guid homeworkId,
        Guid revisionId,
        string sourceImagePath,
        string renderedImagePath,
        string documentJson,
        Guid teacherId,
        int baseRevisionNumber,
        string changeKind = "save")
    {
        if (revisionId == Guid.Empty)
            throw new HomeworkValidationException("HOMEWORK_INVALID_ANNOTATION", "批注版本标识无效");
        var repository = _annotationRepository
            ?? throw new InvalidOperationException("Annotation repository is not configured");
        var homework = await _homeworkRepository.GetByIdAsync(homeworkId)
            ?? throw new HomeworkValidationException("HOMEWORK_NOT_FOUND", "作业不存在");
        if (homework.HomeworkType != HomeworkTypeConstants.Normal)
            throw new HomeworkValidationException("HOMEWORK_NOT_NORMAL", "作业类型不是一次性作业");
        if (homework.TeacherId != teacherId)
            throw new HomeworkValidationException("HOMEWORK_TASK_NOT_OWNED", "该作业不属于当前教师");
        if (homework.Status is not ((int)HomeworkStatus.Submitted) and not ((int)HomeworkStatus.Reviewed))
            throw new HomeworkValidationException("HOMEWORK_INVALID_STATUS", "只有已提交作业可以添加批注");

        var detail = await _homeworkDetailRepository.GetByHomeworkIdAsync(homeworkId)
            ?? throw new HomeworkValidationException("HOMEWORK_DETAIL_NOT_FOUND", "作业详情不存在");
        var normalizedSource = sourceImagePath.Trim();
        if (!detail.ImagePaths.Contains(normalizedSource, StringComparer.Ordinal))
            throw new HomeworkValidationException("HOMEWORK_INVALID_IMAGE_PATH", "批注原图不属于该作业");
        if (!Guid.TryParse(homework.StudentId, out var studentId) || studentId == Guid.Empty)
            throw new HomeworkValidationException("HOMEWORK_VALIDATION_ERROR", "作业学生标识无效");
        var expectedRenderedPath = $"uploads/homework/{homeworkId:D}/{studentId:D}/reviews/{revisionId:D}.jpg";
        if (!string.Equals(renderedImagePath, expectedRenderedPath, StringComparison.Ordinal))
            throw new HomeworkValidationException("HOMEWORK_INVALID_IMAGE_PATH", "批改图片路径无效");
        ValidateAnnotationDocument(documentJson);
        var normalizedChangeKind = NormalizeAnnotationChangeKind(changeKind);

        var duplicate = await repository.GetRevisionAsync(revisionId);
        if (duplicate != null) return duplicate;

        var annotation = await repository.GetByHomeworkAndSourceAsync(homeworkId, normalizedSource);
        var now = DateTimeOffset.UtcNow;
        if (annotation == null)
        {
            if (baseRevisionNumber != 0)
                throw new HomeworkValidationException("HOMEWORK_ANNOTATION_CONFLICT", "批注版本已经变化，请刷新后重试");
            annotation = new HomeworkAnnotationModel
            {
                Id = Guid.NewGuid(), HomeworkId = homeworkId, SourceImagePath = normalizedSource,
                CreatedAt = now, UpdatedAt = now
            };
            await repository.AddAsync(annotation);
        }
        else if (annotation.CurrentRevisionNumber != baseRevisionNumber)
        {
            throw new HomeworkValidationException("HOMEWORK_ANNOTATION_CONFLICT", "批注版本已经变化，请刷新后重试");
        }

        var revision = new HomeworkAnnotationRevisionModel
        {
            Id = revisionId,
            AnnotationId = annotation.Id,
            RevisionNumber = annotation.CurrentRevisionNumber + 1,
            BaseRevisionId = annotation.CurrentRevisionId,
            DocumentJson = documentJson,
            RenderedImagePath = renderedImagePath,
            TeacherId = teacherId,
            ChangeKind = normalizedChangeKind,
            CreatedAt = now
        };
        await repository.AddRevisionAsync(revision);
        annotation.CurrentRevisionId = revision.Id;
        annotation.CurrentRevisionNumber = revision.RevisionNumber;
        annotation.UpdatedAt = now;
        await repository.UpdateAsync(annotation);
        await _unitOfWork.SaveChangesAsync();
        return revision;
    }

    public async Task<HomeworkAnnotationRevisionModel> GetAnnotationRevisionAsync(
        Guid homeworkId, Guid annotationId, Guid revisionId, Guid teacherId)
    {
        var repository = _annotationRepository
            ?? throw new InvalidOperationException("Annotation repository is not configured");
        var homework = await _homeworkRepository.GetByIdAsync(homeworkId)
            ?? throw new HomeworkValidationException("HOMEWORK_NOT_FOUND", "作业不存在");
        if (homework.TeacherId != teacherId)
            throw new HomeworkValidationException("HOMEWORK_TASK_NOT_OWNED", "该作业不属于当前教师");
        var annotation = await repository.GetByIdAsync(annotationId)
            ?? throw new HomeworkValidationException("HOMEWORK_ANNOTATION_NOT_FOUND", "批注不存在");
        var revision = await repository.GetRevisionAsync(revisionId)
            ?? throw new HomeworkValidationException("HOMEWORK_ANNOTATION_NOT_FOUND", "批注版本不存在");
        if (annotation.HomeworkId != homeworkId || revision.AnnotationId != annotationId)
            throw new HomeworkValidationException("HOMEWORK_ANNOTATION_NOT_FOUND", "批注版本不存在");
        return revision;
    }

    public async Task<HomeworkAnnotationRevisionModel> RollbackAnnotationAsync(
        Guid homeworkId, Guid annotationId, Guid targetRevisionId, Guid newRevisionId,
        Guid teacherId, int baseRevisionNumber)
    {
        if (newRevisionId == Guid.Empty)
            throw new HomeworkValidationException("HOMEWORK_INVALID_ANNOTATION", "批注版本标识无效");
        var repository = _annotationRepository
            ?? throw new InvalidOperationException("Annotation repository is not configured");
        var homework = await _homeworkRepository.GetByIdAsync(homeworkId)
            ?? throw new HomeworkValidationException("HOMEWORK_NOT_FOUND", "作业不存在");
        if (homework.TeacherId != teacherId)
            throw new HomeworkValidationException("HOMEWORK_TASK_NOT_OWNED", "该作业不属于当前教师");
        var annotation = await repository.GetByIdAsync(annotationId)
            ?? throw new HomeworkValidationException("HOMEWORK_ANNOTATION_NOT_FOUND", "批注不存在");
        var target = await repository.GetRevisionAsync(targetRevisionId)
            ?? throw new HomeworkValidationException("HOMEWORK_ANNOTATION_NOT_FOUND", "批注版本不存在");
        if (annotation.HomeworkId != homeworkId || target.AnnotationId != annotationId)
            throw new HomeworkValidationException("HOMEWORK_ANNOTATION_NOT_FOUND", "批注版本不存在");
        if (annotation.CurrentRevisionNumber != baseRevisionNumber)
            throw new HomeworkValidationException("HOMEWORK_ANNOTATION_CONFLICT", "批注版本已经变化，请刷新后重试");

        var now = DateTimeOffset.UtcNow;
        var revision = new HomeworkAnnotationRevisionModel
        {
            Id = newRevisionId,
            AnnotationId = annotationId,
            RevisionNumber = annotation.CurrentRevisionNumber + 1,
            BaseRevisionId = annotation.CurrentRevisionId,
            DocumentJson = target.DocumentJson,
            RenderedImagePath = target.RenderedImagePath,
            TeacherId = teacherId,
            ChangeKind = "rollback",
            CreatedAt = now
        };
        await repository.AddRevisionAsync(revision);
        annotation.CurrentRevisionId = revision.Id;
        annotation.CurrentRevisionNumber = revision.RevisionNumber;
        annotation.UpdatedAt = now;
        await repository.UpdateAsync(annotation);
        await _unitOfWork.SaveChangesAsync();
        return revision;
    }

    private static void ValidateAnnotationDocument(string documentJson)
    {
        if (string.IsNullOrWhiteSpace(documentJson) || documentJson.Length > 1_000_000)
            throw new HomeworkValidationException("HOMEWORK_INVALID_ANNOTATION", "批注数据为空或过大");
        try
        {
            using var document = JsonDocument.Parse(documentJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("marks", out var marks)
                || marks.ValueKind != JsonValueKind.Array
                || marks.GetArrayLength() > 2000)
                throw new HomeworkValidationException("HOMEWORK_INVALID_ANNOTATION", "批注数据格式无效");
        }
        catch (JsonException)
        {
            throw new HomeworkValidationException("HOMEWORK_INVALID_ANNOTATION", "批注数据格式无效");
        }
    }

    private static string NormalizeAnnotationChangeKind(string? changeKind)
    {
        var normalized = string.IsNullOrWhiteSpace(changeKind) ? "save" : changeKind.Trim().ToLowerInvariant();
        return normalized is "save" or "mark_revert" or "batch_revert" or "mark_restore" or "batch_restore"
            ? normalized
            : throw new HomeworkValidationException("HOMEWORK_INVALID_ANNOTATION", "批注变更类型无效");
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
            AssignmentInstructions = comments,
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
        if (homework.HomeworkType != HomeworkTypeConstants.Normal)
            throw new HomeworkValidationException("HOMEWORK_NOT_NORMAL", "作业类型不是一次性作业");
        if (homework.Status != (int)HomeworkStatus.Pending
            && homework.Status != (int)HomeworkStatus.Submitted
            && homework.Status != (int)HomeworkStatus.Reviewed)
            throw new HomeworkValidationException("HOMEWORK_INVALID_STATUS", "当前作业状态不允许提交");

        var normalizedPaths = imagePaths?
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => path.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? new List<string>();
        if (normalizedPaths.Count == 0 && string.IsNullOrWhiteSpace(comments))
            throw new HomeworkValidationException(
                "HOMEWORK_IMAGE_OR_COMMENT_REQUIRED",
                "作业图片和备注不能同时为空");
        if (normalizedPaths.Count > MaxSubmissionImageCount)
            throw new HomeworkValidationException(
                "HOMEWORK_INVALID_IMAGE_COUNT",
                $"单次作业图片不能超过{MaxSubmissionImageCount}张");

        var expectedPrefix = $"uploads/homework/{homeworkId:D}/{studentId}/";
        if (normalizedPaths.Any(path => !path.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase)))
            throw new HomeworkValidationException("HOMEWORK_INVALID_IMAGE_PATH", "作业图片路径无效");

        var detail = await _homeworkDetailRepository.GetByHomeworkIdAsync(homeworkId);
        if (detail == null)
            throw new HomeworkValidationException("HOMEWORK_DETAIL_NOT_FOUND", "作业详情不存在");

        var mergedPaths = detail.ImagePaths
            .Concat(normalizedPaths)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (mergedPaths.Count > MaxHomeworkImageCount)
            throw new HomeworkValidationException(
                "HOMEWORK_INVALID_IMAGE_COUNT",
                $"单个作业图片总数不能超过{MaxHomeworkImageCount}张");

        var previousStatus = homework.Status;
        var submittedAt = DateTimeOffset.UtcNow;
        if (previousStatus == (int)HomeworkStatus.Pending)
            homework.Status = (int)HomeworkStatus.Submitted;
        homework.UpdatedAt = submittedAt;

        detail.ImagePaths = mergedPaths;
        if (!string.IsNullOrWhiteSpace(comments))
            detail.SubmissionComments = comments.Trim();
        detail.SubmittedAt = submittedAt;
        await _homeworkDetailRepository.UpdateAsync(detail);

        var processLog = new HomeworkProcessLogModel
        {
            Id = Guid.NewGuid(),
            HomeworkId = homeworkId,
            Action = (int)ProcessAction.Submitted,
            Details = previousStatus == (int)HomeworkStatus.Pending
                ? "Homework submitted"
                : "Homework submission updated",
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
        if (!Guid.TryParse(reviewerId, out var reviewerGuid) || reviewerGuid == Guid.Empty)
            throw new HomeworkValidationException("HOMEWORK_FORBIDDEN", "无法识别批阅教师");
        if (homework.TeacherId != reviewerGuid)
            throw new HomeworkValidationException("HOMEWORK_TASK_NOT_OWNED", "该作业不属于当前教师");
        if (homework.HomeworkType != HomeworkTypeConstants.Normal)
            throw new HomeworkValidationException("HOMEWORK_NOT_NORMAL", "作业类型不是一次性作业");
        if (homework.Status != (int)HomeworkStatus.Submitted)
            throw new HomeworkValidationException("HOMEWORK_INVALID_STATUS", "只有已提交作业可以批阅");
        if (score is < 0 or > 100)
            throw new HomeworkValidationException("HOMEWORK_INVALID_SCORE", "评分必须在0到100之间");

        var detail = await _homeworkDetailRepository.GetByHomeworkIdAsync(homeworkId);
        if (detail == null)
            throw new HomeworkValidationException("HOMEWORK_DETAIL_NOT_FOUND", "作业详情不存在");

        homework.Status = (int)HomeworkStatus.Reviewed;
        homework.UpdatedAt = DateTimeOffset.UtcNow;
        detail.Score = score;
        detail.ReviewComments = string.IsNullOrWhiteSpace(reviewComments) ? null : reviewComments.Trim();
        detail.ReviewedBy = reviewerGuid;
        detail.ReviewedAt = DateTimeOffset.UtcNow;

        var processLog = new HomeworkProcessLogModel
        {
            Id = Guid.NewGuid(),
            HomeworkId = homeworkId,
            Action = (int)ProcessAction.Reviewed,
            Details = $"Homework reviewed. Score: {score}",
            CreatedAt = DateTimeOffset.UtcNow
        };
        await _processLogRepository.AddAsync(processLog);

        await _homeworkDetailRepository.UpdateAsync(detail);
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
        var distinctStudentIds = NormalizeDistinctStudentIds(studentIds);
        if (distinctStudentIds.Count == 0)
            throw new HomeworkValidationException("HOMEWORK_STUDENT_IDS_REQUIRED", "Student IDs cannot be empty");

        if (periodDays <= 0)
            throw new HomeworkValidationException("HOMEWORK_INVALID_PERIOD_DAYS", "Period days must be positive");

        if (startDate == default)
            throw new HomeworkValidationException("HOMEWORK_INVALID_DATE", "Start date is invalid");

        if (subject < 0 || subject > 9)
            throw new HomeworkValidationException("HOMEWORK_INVALID_SUBJECT", "Subject value invalid (valid: 0-9)");

        // One stable batch id for the whole request: every student homework row shares it.
        var batchId = Guid.NewGuid();
        var homeworkIds = new List<Guid>();

        foreach (var studentId in distinctStudentIds)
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
                BatchId = batchId,
                CreatedAt = DateTimeOffset.UtcNow
            };

            await _homeworkRepository.AddAsync(homework);
            homeworkIds.Add(homework.Id);

            _logger.LogInformation(
                "PeriodicCheckIn homework created: Id={HomeworkId}, Student={StudentId}, Teacher={TeacherId}, Batch={BatchId}, Days={PeriodDays}",
                homework.Id, studentId, teacherId, batchId, periodDays);
        }

        await _unitOfWork.SaveChangesAsync();
        return homeworkIds;
    }

    public async Task<CalendarViewModel> GetCalendarAsync(Guid homeworkId, Guid studentId)
    {
        var homework = await _homeworkRepository.GetByIdAsync(homeworkId);
        if (homework == null)
            throw new HomeworkValidationException("HOMEWORK_NOT_FOUND", "Homework not found");

        if (homework.HomeworkType != HomeworkTypeConstants.PeriodicCheckIn)
            throw new HomeworkValidationException("HOMEWORK_NOT_PERIODIC", "Homework is not PeriodicCheckIn type");

        EnsureStudentOwnsHomework(homework, studentId);

        return await BuildCalendarAsync(homework, studentId);
    }

    /// <summary>
    /// Returns one student's check-in calendar for the teacher who owns the task, so the teacher
    /// can review the images the student uploaded on each day.
    ///
    /// <paramref name="homeworkId"/> is the batch's representative Homework row (the identifier the
    /// teacher task list hands out). PeriodicCheckIn stores one Homework row per student, so the
    /// requested student's own row is resolved within the batch before the calendar is built.
    /// </summary>
    public async Task<CalendarViewModel> GetStudentCalendarForTeacherAsync(
        Guid homeworkId, Guid teacherId, Guid studentId)
    {
        var homework = await _homeworkRepository.GetByIdAsync(homeworkId);
        if (homework == null)
            throw new HomeworkValidationException("HOMEWORK_NOT_FOUND", "Homework not found");

        if (homework.HomeworkType != HomeworkTypeConstants.PeriodicCheckIn)
            throw new HomeworkValidationException("HOMEWORK_NOT_PERIODIC", "Homework is not PeriodicCheckIn type");

        // Only the owning teacher may review a student's check-in images.
        if (homework.TeacherId != teacherId)
            throw new HomeworkValidationException("HOMEWORK_TASK_NOT_OWNED", "Task does not belong to the current teacher");

        var siblings = await _homeworkRepository.GetSiblingsByBatchAsync(homework);
        var studentHomework = siblings.FirstOrDefault(h =>
            Guid.TryParse(h.StudentId, out var siblingStudentId) && siblingStudentId == studentId);

        if (studentHomework == null)
            throw new HomeworkValidationException("HOMEWORK_NOT_FOUND", "Student is not assigned to this task");

        // Legacy batches are grouped by task configuration rather than BatchId. Re-check ownership
        // on the resolved row so that grouping fallback can never widen the teacher's reach.
        if (studentHomework.TeacherId != teacherId)
            throw new HomeworkValidationException("HOMEWORK_TASK_NOT_OWNED", "Task does not belong to the current teacher");

        return await BuildCalendarAsync(studentHomework, studentId);
    }

    /// <summary>
    /// Builds the day-by-day view over a PeriodicCheckIn task window. Days without a submission
    /// are reported as absent so both the student and the teacher see the same window shape.
    /// </summary>
    private async Task<CalendarViewModel> BuildCalendarAsync(HomeworkModel homework, Guid studentId)
    {
        var submissions = await _dailySubmissionRepository.GetByHomeworkAndStudentAsync(homework.Id, studentId);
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
                entry.ImagePaths = new List<string>(sub.ImagePaths);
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
            throw new HomeworkValidationException("HOMEWORK_NOT_FOUND", "Homework not found");

        if (homework.HomeworkType != HomeworkTypeConstants.PeriodicCheckIn)
            throw new HomeworkValidationException("HOMEWORK_NOT_PERIODIC", "Homework is not PeriodicCheckIn type");

        EnsureStudentOwnsHomework(homework, studentId);

        var startDate = homework.StartDate ?? DateOnly.FromDateTime(DateTimeOffset.UtcNow.Date);
        var periodDays = homework.PeriodDays ?? 0;
        var windowEnd = startDate.AddDays(periodDays - 1);

        if (subDate < startDate || subDate > windowEnd)
            throw new HomeworkValidationException("HOMEWORK_OUT_OF_RANGE", "Submission date is out of task range");

        // Validate subDate equals today in user's local timezone.
        // timezoneOffsetMinutes: minutes to add to UTC to get local time (positive east of UTC).
        var userLocalNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(timezoneOffsetMinutes));
        var userToday = DateOnly.FromDateTime(userLocalNow.Date);
        if (subDate != userToday)
            throw new HomeworkValidationException("HOMEWORK_NOT_TODAY", "Can only submit for today");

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

    public async Task<List<StudentProgressModel>> GetStudentsProgressAsync(Guid homeworkId, Guid teacherId)
    {
        var homework = await _homeworkRepository.GetByIdAsync(homeworkId);
        if (homework == null)
            throw new HomeworkValidationException("HOMEWORK_NOT_FOUND", "Homework not found");

        if (homework.HomeworkType != HomeworkTypeConstants.PeriodicCheckIn)
            throw new HomeworkValidationException("HOMEWORK_NOT_PERIODIC", "Homework is not PeriodicCheckIn type");

        // Only the owning teacher may view student progress.
        if (homework.TeacherId != teacherId)
            throw new HomeworkValidationException("HOMEWORK_TASK_NOT_OWNED", "Task does not belong to the current teacher");

        // PeriodicCheckIn stores one Homework row per student and aggregates the complete batch.
        // BatchId is preferred; legacy rows use the full task configuration signature.
        var siblings = await _homeworkRepository.GetSiblingsByBatchAsync(homework);
        var siblingHomeworkIds = siblings.Select(h => h.Id).Distinct().ToList();

        var submissions = await _dailySubmissionRepository.GetByHomeworkIdsAsync(siblingHomeworkIds);
        var submissionsByStudent = submissions.ToLookup(s => s.StudentId);

        var periodDays = homework.PeriodDays ?? 0;
        var result = new List<StudentProgressModel>();
        var seenStudentIds = new HashSet<Guid>();

        foreach (var sibling in siblings)
        {
            if (!Guid.TryParse(sibling.StudentId, out var studentGuid)
                || !seenStudentIds.Add(studentGuid))
                continue;

            var studentSubmissions = submissionsByStudent[studentGuid].ToList();
            var actualDays = studentSubmissions
                .Where(s => s.Status == SubmissionStatusConstants.Submitted)
                .Select(s => s.SubDate)
                .Distinct()
                .Count();
            var completionRate = periodDays > 0
                ? Math.Min((double)actualDays / periodDays, 1d)
                : 0;

            result.Add(new StudentProgressModel
            {
                StudentId = studentGuid.ToString(),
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

    private static List<string> NormalizeDistinctStudentIds(IEnumerable<string>? studentIds)
    {
        var result = new List<string>();
        if (studentIds == null)
            return result;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var studentId in studentIds)
        {
            if (string.IsNullOrWhiteSpace(studentId))
                continue;

            var normalizedStudentId = studentId.Trim();
            if (seen.Add(normalizedStudentId))
                result.Add(normalizedStudentId);
        }

        return result;
    }

    private static void EnsureStudentOwnsHomework(HomeworkModel homework, Guid requestStudentId)
    {
        if (!Guid.TryParse(homework.StudentId, out var ownerStudentId)
            || ownerStudentId != requestStudentId)
        {
            throw new HomeworkValidationException(
                "HOMEWORK_NOT_OWNER",
                "Student is not the owner of this homework");
        }
    }

    /// <summary>
    /// Lists PeriodicCheckIn batches for the teacher ID injected by the trusted BFF.
    /// </summary>
    public async Task<(List<PeriodicBatchSummaryModel> Items, int TotalCount)> GetTeacherPeriodicTasksAsync(
        Guid teacherId, int subject, int page, int size)
    {
        if (page <= 0) page = 1;
        if (size <= 0) size = 20;
        if (size > 100) size = 100;

        return await _homeworkRepository.GetPeriodicBatchesByTeacherAsync(teacherId, subject, page, size);
    }

    public async Task<(List<TeacherTaskSummaryModel> Items, int TotalCount)> GetTeacherTasksAsync(
        Guid teacherId, int subject, int status, string? homeworkType, int page, int size)
    {
        if (teacherId == Guid.Empty)
            throw new HomeworkValidationException("HOMEWORK_FORBIDDEN", "无法识别教师身份");
        if (page <= 0) page = 1;
        if (size <= 0) size = 20;
        if (size > 100) size = 100;

        return await _homeworkRepository.GetTeacherTasksAsync(
            teacherId, subject, status, homeworkType, page, size);
    }

    public Task<(List<string> Paths, bool HasMore)> GetImageReferencesAsync(int page, int size)
    {
        if (page <= 0) page = 1;
        if (size <= 0) size = 500;
        if (size > 1000) size = 1000;
        return _homeworkRepository.GetImageReferencesAsync(page, size);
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

        // Normal homework creation does not require images or comments.
        // Submission validation remains in SubmitHomeworkAsync.
        var isNormal = string.IsNullOrEmpty(homework.HomeworkType)
                       || homework.HomeworkType == HomeworkTypeConstants.Normal;

        if (isNormal && (!homework.TeacherId.HasValue || homework.TeacherId == Guid.Empty))
            errors.Add($"{prefix}缺少教师ID");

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
            // For normal homework, validate only the image limit when images are provided.
            if (imagePaths != null && imagePaths.Count > 9)
                errors.Add($"{prefix}作业图片不能超过9张");
        }

        if (errors.Count > 0)
            throw new HomeworkValidationException(string.Join("; ", errors));
    }
}
