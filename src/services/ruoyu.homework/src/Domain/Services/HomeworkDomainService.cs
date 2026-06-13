using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Homework.Contract.Protos;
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
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<HomeworkDomainService> _logger;

    public HomeworkDomainService(
        IHomeworkRepository homeworkRepository,
        IHomeworkDetailRepository homeworkDetailRepository,
        IHomeworkProcessLogRepository processLogRepository,
        IUnitOfWork unitOfWork,
        ILogger<HomeworkDomainService> logger)
    {
        _homeworkRepository = homeworkRepository;
        _homeworkDetailRepository = homeworkDetailRepository;
        _processLogRepository = processLogRepository;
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
        string studentId, int subject, int grade, int status, int page, int size)
    {
        if (page <= 0) page = 1;
        if (size <= 0) size = 10;
        if (size > 100) size = 100;

        return await _homeworkRepository.GetListAsync(studentId, subject, grade, status, page, size);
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

    private static void ValidateHomeworkData(HomeworkModel homework,
        List<string>? imagePaths, string? comments, string prefix)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(homework.StudentId))
            errors.Add($"{prefix}缺少学生ID");

        if (homework.Subject < 0 || homework.Subject > 9)
            errors.Add($"{prefix}学科值无效（有效范围：0-9）");

        if (homework.Grade < 0 || homework.Grade > 12)
            errors.Add($"{prefix}年级值无效（有效范围：0-12）");

        var hasImages = imagePaths != null && imagePaths.Count > 0;
        var hasComments = !string.IsNullOrWhiteSpace(comments);

        if (!hasImages && !hasComments)
            errors.Add($"{prefix}作业图片和备注不能同时为空，至少需要提供一项");

        if (hasImages && imagePaths!.Count > 9)
            errors.Add($"{prefix}作业图片不能超过9张");

        if (errors.Count > 0)
            throw new HomeworkValidationException(string.Join("; ", errors));
    }
}
