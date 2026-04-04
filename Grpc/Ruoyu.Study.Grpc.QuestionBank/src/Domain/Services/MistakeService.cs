using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.QuestionBank.Database;
using Ruoyu.Study.QuestionBank.Database.Entity;
using Ruoyu.Study.QuestionBank.Database.Oss;

namespace Ruoyu.Study.QuestionBank.Domain.Services;

public interface IMistakeService
{
    Task<Mistake?> AddAsync(Mistake entity);
    Task<Mistake?> GetAsync(string id);
    Task<Mistake?> GetByStudentAsync(string id, string studentId);
    Task<(List<Mistake> items, int totalPages, int totalCount)> SearchAsync(
        string studentId, int? subject, int? grade, int? type, DateTime? startDate, DateTime? endDate, int page, int size);
    Task<bool> UpdateAsync(Mistake entity);
    Task<bool> DeleteAsync(string id);
    Task<bool> ArchiveAsync(string id);
}

public class MistakeService : IMistakeService
{
    private readonly QuestionBankDbContext _dbContext;

    public MistakeService(QuestionBankDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Mistake?> AddAsync(Mistake entity)
    {
        entity.Id = Guid.NewGuid().ToString();
        entity.Date = DateTime.UtcNow;
        entity.CreatedAt = DateTime.UtcNow;

        _dbContext.Mistakes.Add(entity);
        await _dbContext.SaveChangesAsync();
        return entity;
    }

    public async Task<Mistake?> GetAsync(string id)
    {
        return await _dbContext.Mistakes.FindAsync(id);
    }

    public async Task<Mistake?> GetByStudentAsync(string id, string studentId)
    {
        return await _dbContext.Mistakes
            .FirstOrDefaultAsync(m => m.Id == id && m.StudentId == studentId);
    }

    public async Task<(List<Mistake> items, int totalPages, int totalCount)> SearchAsync(
        string studentId, int? subject, int? grade, int? type, DateTime? startDate, DateTime? endDate, int page, int size)
    {
        if (page < 1) page = 1;
        if (size < 1) size = 10;

        var query = _dbContext.Mistakes.Where(m => m.StudentId == studentId && !m.IsArchived);

        if (subject.HasValue && subject.Value > 0)
        {
            query = query.Where(m => m.Subject == subject.Value);
        }

        if (grade.HasValue && grade.Value > 0)
        {
            query = query.Where(m => m.Grade == grade.Value);
        }

        if (type.HasValue && type.Value > 0)
        {
            query = query.Where(m => m.Type == type.Value);
        }

        if (startDate.HasValue)
        {
            query = query.Where(m => m.Date >= startDate.Value);
        }

        if (endDate.HasValue)
        {
            query = query.Where(m => m.Date <= endDate.Value);
        }

        var totalCount = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)size);

        var items = await query
            .OrderByDescending(m => m.Date)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync();

        return (items, totalPages, totalCount);
    }

    public async Task<bool> UpdateAsync(Mistake entity)
    {
        var existing = await _dbContext.Mistakes.FindAsync(entity.Id);
        if (existing == null) return false;

        existing.Content = entity.Content;
        existing.CorrectAnswer = entity.CorrectAnswer;
        existing.StudentAnswer = entity.StudentAnswer;
        existing.Comments = entity.Comments;
        existing.Type = entity.Type;
        existing.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(string id)
    {
        var mistake = await _dbContext.Mistakes.FindAsync(id);
        if (mistake == null) return false;

        _dbContext.Mistakes.Remove(mistake);
        await _dbContext.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ArchiveAsync(string id)
    {
        var mistake = await _dbContext.Mistakes.FindAsync(id);
        if (mistake == null) return false;

        mistake.IsArchived = true;
        mistake.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();
        return true;
    }
}

/// <summary>
/// 错题图片上传服务
/// </summary>
public interface IOssMistakeService
{
    /// <summary>
    /// 上传单张图片
    /// </summary>
    Task<string> UploadImageAsync(Stream stream, string fileName, string contentType);

    /// <summary>
    /// 上传多张图片（用于多页排版）
    /// </summary>
    Task<List<string>> UploadImagesAsync(IEnumerable<(Stream stream, string fileName, string contentType)> images);

    /// <summary>
    /// 上传缩略图
    /// </summary>
    Task<string> UploadThumbAsync(Stream stream, string fileName, string contentType);

    /// <summary>
    /// 上传多张缩略图
    /// </summary>
    Task<List<string>> UploadThumbsAsync(IEnumerable<(Stream stream, string fileName, string contentType)> thumbs);

    /// <summary>
    /// 下载图片
    /// </summary>
    Task<Stream> DownloadImageAsync(string path);

    /// <summary>
    /// 批量下载图片
    /// </summary>
    Task<List<Stream>> DownloadImagesAsync(IEnumerable<string> paths);

    /// <summary>
    /// 删除图片
    /// </summary>
    Task<bool> DeleteImageAsync(string path);

    /// <summary>
    /// 批量删除图片
    /// </summary>
    Task<int> DeleteImagesAsync(IEnumerable<string> paths);

    /// <summary>
    /// 获取图片访问URL
    /// </summary>
    string GetImageUrl(string path);

    /// <summary>
    /// 批量获取图片访问URL
    /// </summary>
    List<string> GetImageUrls(IEnumerable<string> paths);
}

public class OssMistakeService : IOssMistakeService
{
    private readonly IOssService _ossService;

    public OssMistakeService(IOssService ossService)
    {
        _ossService = ossService;
    }

    public async Task<string> UploadImageAsync(Stream stream, string fileName, string contentType)
    {
        return await _ossService.UploadAsync(stream, fileName, contentType, OssBucket.Mistakes);
    }

    public async Task<List<string>> UploadImagesAsync(IEnumerable<(Stream stream, string fileName, string contentType)> images)
    {
        return await _ossService.UploadManyAsync(images, OssBucket.Mistakes);
    }

    public async Task<string> UploadThumbAsync(Stream stream, string fileName, string contentType)
    {
        return await _ossService.UploadAsync(stream, fileName, contentType, OssBucket.Thumbs);
    }

    public async Task<List<string>> UploadThumbsAsync(IEnumerable<(Stream stream, string fileName, string contentType)> thumbs)
    {
        return await _ossService.UploadManyAsync(thumbs, OssBucket.Thumbs);
    }

    public async Task<Stream> DownloadImageAsync(string path)
    {
        return await _ossService.DownloadAsync(path);
    }

    public async Task<List<Stream>> DownloadImagesAsync(IEnumerable<string> paths)
    {
        return await _ossService.DownloadManyAsync(paths);
    }

    public async Task<bool> DeleteImageAsync(string path)
    {
        return await _ossService.DeleteAsync(path);
    }

    public async Task<int> DeleteImagesAsync(IEnumerable<string> paths)
    {
        return await _ossService.DeleteManyAsync(paths);
    }

    public string GetImageUrl(string path)
    {
        return _ossService.GetPresignedUrl(path);
    }

    public List<string> GetImageUrls(IEnumerable<string> paths)
    {
        return _ossService.GetPresignedUrls(paths);
    }
}

public interface IProcessLogService
{
    Task<ProcessLog> AddAsync(string mistakeId, int action, string? details);
    Task<List<ProcessLog>> GetByMistakeAsync(string mistakeId);
}

public class ProcessLogService : IProcessLogService
{
    private readonly QuestionBankDbContext _dbContext;

    public ProcessLogService(QuestionBankDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ProcessLog> AddAsync(string mistakeId, int action, string? details)
    {
        var log = new ProcessLog
        {
            Id = Guid.NewGuid().ToString(),
            MistakeId = mistakeId,
            Action = action,
            Details = details,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.ProcessLogs.Add(log);
        await _dbContext.SaveChangesAsync();
        return log;
    }

    public async Task<List<ProcessLog>> GetByMistakeAsync(string mistakeId)
    {
        return await _dbContext.ProcessLogs
            .Where(p => p.MistakeId == mistakeId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();
    }
}
