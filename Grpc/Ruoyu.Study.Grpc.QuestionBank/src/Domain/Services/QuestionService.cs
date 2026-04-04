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

public interface IQuestionService
{
    Task<Question?> AddAsync(string userId, Question entity, int subject, int grade);
    Task<Question?> GetAsync(string id);
    Task<bool> UpdateAsync(Question entity);
    Task<(List<Question> items, int totalPages, int totalCount)> SearchAsync(string? keyword, int? level, int? type, int subject, int grade, int page, int size);
    Task<List<Question>> GetByIdsAsync(List<string> ids);
    Task<bool> DeleteAsync(string id);
}

public class QuestionService : IQuestionService
{
    private readonly QuestionBankDbContext _dbContext;

    public QuestionService(QuestionBankDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Question?> AddAsync(string userId, Question entity, int subject, int grade)
    {
        if (entity == null || (entity.PicturePathList.Count == 0 && string.IsNullOrEmpty(entity.Content)))
        {
            throw new ArgumentNullException(nameof(entity));
        }

        entity.Id = Guid.NewGuid().ToString();
        entity.CreatedAt = DateTime.UtcNow;
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UserId = userId;
        entity.Subject = subject;
        entity.Grade = grade;

        _dbContext.Questions.Add(entity);
        await _dbContext.SaveChangesAsync();
        return entity;
    }

    public async Task<Question?> GetAsync(string id)
    {
        return await _dbContext.Questions.FindAsync(id);
    }

    public async Task<bool> UpdateAsync(Question entity)
    {
        var existing = await _dbContext.Questions.FindAsync(entity.Id);
        if (existing == null) return false;

        existing.Content = entity.Content;
        existing.Level = entity.Level;
        existing.Type = entity.Type;
        existing.Grade = entity.Grade;
        existing.Subject = entity.Subject;
        existing.StudentId = entity.StudentId;
        existing.MistakeId = entity.MistakeId;
        existing.UpdatedAt = DateTime.UtcNow;
        existing.PicturePaths = entity.PicturePaths;

        await _dbContext.SaveChangesAsync();
        return true;
    }

    public async Task<(List<Question> items, int totalPages, int totalCount)> SearchAsync(
        string? keyword, int? level, int? type,
        int subject, int grade, int page, int size)
    {
        if (page < 1) page = 1;
        if (size < 1) size = 10;

        var query = _dbContext.Questions.AsQueryable();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            query = query.Where(q => q.Content != null && EF.Functions.ILike(q.Content, $"%{keyword}%"));
        }

        if (level.HasValue && level.Value > 0)
        {
            query = query.Where(q => q.Level == level.Value);
        }

        if (type.HasValue && type.Value > 0)
        {
            query = query.Where(q => q.Type == type.Value);
        }

        query = query.Where(q => q.Subject == subject && q.Grade == grade);

        var totalCount = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)size);

        var items = await query
            .OrderByDescending(q => q.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync();

        return (items, totalPages, totalCount);
    }

    public async Task<List<Question>> GetByIdsAsync(List<string> ids)
    {
        return await _dbContext.Questions
            .Where(q => ids.Contains(q.Id))
            .OrderByDescending(q => q.CreatedAt)
            .ToListAsync();
    }

    public async Task<bool> DeleteAsync(string id)
    {
        var question = await _dbContext.Questions.FindAsync(id);
        if (question == null) return false;

        _dbContext.Questions.Remove(question);
        await _dbContext.SaveChangesAsync();
        return true;
    }
}

/// <summary>
/// 题目图片上传服务
/// </summary>
public interface IOssQuestionService
{
    /// <summary>
    /// 上传单张图片
    /// </summary>
    Task<string> UploadPictureAsync(Stream stream, string fileName, string contentType);

    /// <summary>
    /// 上传多张图片
    /// </summary>
    Task<List<string>> UploadPicturesAsync(IEnumerable<(Stream stream, string fileName, string contentType)> pictures);

    /// <summary>
    /// 下载图片
    /// </summary>
    Task<Stream> DownloadPictureAsync(string path);

    /// <summary>
    /// 批量下载图片
    /// </summary>
    Task<List<Stream>> DownloadPicturesAsync(IEnumerable<string> paths);

    /// <summary>
    /// 删除图片
    /// </summary>
    Task<bool> DeletePictureAsync(string path);

    /// <summary>
    /// 批量删除图片
    /// </summary>
    Task<int> DeletePicturesAsync(IEnumerable<string> paths);

    /// <summary>
    /// 获取图片访问URL
    /// </summary>
    string GetPictureUrl(string path);

    /// <summary>
    /// 批量获取图片访问URL
    /// </summary>
    List<string> GetPictureUrls(IEnumerable<string> paths);
}

public class OssQuestionService : IOssQuestionService
{
    private readonly IOssService _ossService;

    public OssQuestionService(IOssService ossService)
    {
        _ossService = ossService;
    }

    public async Task<string> UploadPictureAsync(Stream stream, string fileName, string contentType)
    {
        return await _ossService.UploadAsync(stream, fileName, contentType, OssBucket.Questions);
    }

    public async Task<List<string>> UploadPicturesAsync(IEnumerable<(Stream stream, string fileName, string contentType)> pictures)
    {
        return await _ossService.UploadManyAsync(pictures, OssBucket.Questions);
    }

    public async Task<Stream> DownloadPictureAsync(string path)
    {
        return await _ossService.DownloadAsync(path);
    }

    public async Task<List<Stream>> DownloadPicturesAsync(IEnumerable<string> paths)
    {
        return await _ossService.DownloadManyAsync(paths);
    }

    public async Task<bool> DeletePictureAsync(string path)
    {
        return await _ossService.DeleteAsync(path);
    }

    public async Task<int> DeletePicturesAsync(IEnumerable<string> paths)
    {
        return await _ossService.DeleteManyAsync(paths);
    }

    public string GetPictureUrl(string path)
    {
        return _ossService.GetPresignedUrl(path);
    }

    public List<string> GetPictureUrls(IEnumerable<string> paths)
    {
        return _ossService.GetPresignedUrls(paths);
    }
}
