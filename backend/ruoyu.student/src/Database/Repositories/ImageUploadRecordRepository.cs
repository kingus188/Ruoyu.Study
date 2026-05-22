using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Database.Repositories;

public class ImageUploadRecordRepository : IImageUploadRecordRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly StudentDbContext _dbContext;

    public ImageUploadRecordRepository(StudentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(ImageUploadRecordModel model)
    {
        var entity = new ImageUploadRecordEntity
        {
            Id = model.Id,
            StudentId = model.StudentId,
            Status = model.Status,
            Classification = model.Classification,
            Subject = model.Subject,
            Grade = model.Grade,
            ImagePaths = JsonSerializer.Serialize(model.ImagePaths, JsonOptions),
            ImageRotations = JsonSerializer.Serialize(model.ImageRotations, JsonOptions),
            Comments = model.Comments,
            CreatedAt = model.CreatedAt,
            UpdatedAt = model.UpdatedAt,
            Version = 0
        };
        await _dbContext.Set<ImageUploadRecordEntity>().AddAsync(entity).ConfigureAwait(false);
    }

    public async Task<ImageUploadRecordModel?> GetByIdAsync(Guid id)
    {
        var entity = await _dbContext.Set<ImageUploadRecordEntity>().FindAsync(id).ConfigureAwait(false);
        return entity == null ? null : ToModel(entity);
    }

    public async Task<ImageUploadRecordModel?> GetByIdAndStudentIdAsync(Guid id, string studentId)
    {
        var entity = await _dbContext.Set<ImageUploadRecordEntity>()
            .FirstOrDefaultAsync(e => e.Id == id && e.StudentId == studentId)
            .ConfigureAwait(false);
        return entity == null ? null : ToModel(entity);
    }

    public async Task<(List<ImageUploadRecordModel> Items, int TotalCount)> GetListAsync(
        string studentId, int status, int classification, int page, int pageSize)
    {
        var query = _dbContext.Set<ImageUploadRecordEntity>().AsQueryable();

        if (!string.IsNullOrWhiteSpace(studentId))
            query = query.Where(e => e.StudentId == studentId);

        if (status > 0)
            query = query.Where(e => e.Status == status);

        if (classification >= 0)
            query = query.Where(e => e.Classification == classification);

        var totalCount = await query.CountAsync().ConfigureAwait(false);

        var entities = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync().ConfigureAwait(false);

        var items = entities.Select(ToModel).ToList();
        return (items, totalCount);
    }

    public async Task<List<ImageUploadRecordModel>> GetExpiredRecordsAsync(int status, DateTimeOffset cutoff, int limit)
    {
        var entities = await _dbContext.Set<ImageUploadRecordEntity>()
            .Where(e => e.Status == status && e.CreatedAt < cutoff)
            .OrderBy(e => e.CreatedAt)
            .Take(limit)
            .ToListAsync().ConfigureAwait(false);

        return entities.Select(ToModel).ToList();
    }

    public async Task<List<ImageUploadRecordModel>> GetByStatusAsync(int status, int limit)
    {
        var entities = await _dbContext.Set<ImageUploadRecordEntity>()
            .Where(e => e.Status == status)
            .OrderBy(e => e.CreatedAt)
            .Take(limit)
            .ToListAsync().ConfigureAwait(false);

        return entities.Select(ToModel).ToList();
    }

    public async Task<List<ImageUploadRecordModel>> GetByClassificationAsync(
        int classification, int limit, CancellationToken cancellationToken = default)
    {
        var entities = await _dbContext.Set<ImageUploadRecordEntity>()
            .Where(e => e.Status == (int)Domain.Services.UploadStatus.Completed && e.Classification == classification)
            .OrderBy(e => e.UpdatedAt ?? e.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return entities.Select(ToModel).ToList();
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var entity = await _dbContext.Set<ImageUploadRecordEntity>().FindAsync(id).ConfigureAwait(false);
        if (entity == null) return false;

        _dbContext.Set<ImageUploadRecordEntity>().Remove(entity);
        return true;
    }

    public async Task UpdateAsync(ImageUploadRecordModel model)
    {
        var entity = await _dbContext.Set<ImageUploadRecordEntity>().FindAsync(model.Id).ConfigureAwait(false);
        if (entity == null) return;

        entity.Status = model.Status;
        entity.Classification = model.Classification;
        entity.Subject = model.Subject;
        entity.Grade = model.Grade;
        entity.ImagePaths = JsonSerializer.Serialize(model.ImagePaths, JsonOptions);
        entity.ImageRotations = JsonSerializer.Serialize(model.ImageRotations, JsonOptions);
        entity.Comments = model.Comments;
        entity.UpdatedAt = model.UpdatedAt;
        entity.Version = model.Version + 1;

        _dbContext.Entry(entity).Property(e => e.Version).OriginalValue = model.Version;
        _dbContext.Set<ImageUploadRecordEntity>().Update(entity);
    }

    private static ImageUploadRecordModel ToModel(ImageUploadRecordEntity entity)
    {
        return new ImageUploadRecordModel
        {
            Id = entity.Id,
            StudentId = entity.StudentId,
            Status = entity.Status,
            Classification = entity.Classification,
            Subject = entity.Subject,
            Grade = entity.Grade,
            ImagePaths = ParseImagePaths(entity.ImagePaths),
            ImageRotations = ParseImageRotations(entity.ImageRotations),
            Comments = entity.Comments,
            CreatedAt = entity.CreatedAt,
            UpdatedAt = entity.UpdatedAt,
            Version = entity.Version
        };
    }

    private static List<string> ParseImagePaths(string? rawImagePaths)
    {
        if (string.IsNullOrWhiteSpace(rawImagePaths))
        {
            return new();
        }

        try
        {
            using var document = JsonDocument.Parse(rawImagePaths);
            if (document.RootElement.ValueKind == JsonValueKind.Array)
            {
                return document.RootElement.EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.String)
                    .Select(item => item.GetString())
                    .Where(path => !string.IsNullOrWhiteSpace(path))
                    .Cast<string>()
                    .ToList();
            }

            if (document.RootElement.ValueKind == JsonValueKind.String)
            {
                var singlePath = document.RootElement.GetString();
                return string.IsNullOrWhiteSpace(singlePath) ? new() : new List<string> { singlePath };
            }
        }
        catch (JsonException)
        {
            // 兼容历史脏数据：把非 JSON 内容当作单路径字符串处理。
        }

        return new List<string> { rawImagePaths };
    }

    private static List<int> ParseImageRotations(string? rawImageRotations)
    {
        if (string.IsNullOrWhiteSpace(rawImageRotations))
        {
            return new();
        }

        try
        {
            using var document = JsonDocument.Parse(rawImageRotations);
            if (document.RootElement.ValueKind == JsonValueKind.Array)
            {
                return document.RootElement.EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.Number)
                    .Select(item => item.GetInt32())
                    .ToList();
            }
        }
        catch (JsonException)
        {
            // 忽略解析错误，返回空列表
        }

        return new();
    }
}
