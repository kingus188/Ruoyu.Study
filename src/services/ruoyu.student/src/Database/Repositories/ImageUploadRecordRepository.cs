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
            ImagePaths = JsonSerializer.Serialize(model.ImagePaths, JsonOptions),
            ImageRotations = JsonSerializer.Serialize(model.ImageRotations, JsonOptions),
            Comments = model.Comments,
            ReturnReason = model.ReturnReason,
            CreatedAt = model.CreatedAt,
            UpdatedAt = model.UpdatedAt,
            PendingModel = model,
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
        string studentId, int status, int page, int pageSize)
    {
        var query = _dbContext.Set<ImageUploadRecordEntity>().AsQueryable();

        if (!string.IsNullOrWhiteSpace(studentId))
            query = query.Where(e => e.StudentId == studentId);

        if (status > 0)
            query = query.Where(e => e.Status == status);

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
            .Where(e => e.Status == status && e.CreatedAt < cutoff &&
                !_dbContext.UploadSourceSnapshots.Any(snapshot => snapshot.SourceUploadId == e.Id && !_dbContext.SourceHandoffReceipts.Any(receipt => receipt.SnapshotId == snapshot.SnapshotId)))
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

    public async Task<(List<ImageUploadRecordModel> Items, int TotalCount)> GetByStatusPagedAsync(int status, int page, int pageSize)
    {
        var query = _dbContext.Set<ImageUploadRecordEntity>()
            .Where(e => e.Status == status);

        var totalCount = await query.CountAsync().ConfigureAwait(false);

        var entities = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync().ConfigureAwait(false);

        var items = entities.Select(ToModel).ToList();
        return (items, totalCount);
    }

    public Task<DateTimeOffset> GetDatabaseTimeAsync(CancellationToken cancellationToken) =>
        _dbContext.Database.SqlQueryRaw<DateTimeOffset>("SELECT clock_timestamp() AS \"Value\"")
            .SingleAsync(cancellationToken);

    public async Task<List<ImageUploadRecordModel>> ScanProcessingAsync(
        DateTimeOffset fence, DateTimeOffset? lastCreatedAt, Guid? lastId, int limit, CancellationToken cancellationToken)
    {
        IQueryable<ImageUploadRecordEntity> query = _dbContext.ImageUploadRecords.AsNoTracking()
            .Where(e => e.Status == 2 && e.ProcessingEnteredAt <= fence);

        if (lastCreatedAt.HasValue && lastId.HasValue)
        {
            // PostgreSQL compares UUIDs in the same order used by ORDER BY id.
            query = _dbContext.ImageUploadRecords.FromSqlInterpolated($"SELECT * FROM image_upload_record WHERE status = 2 AND processing_entered_at <= {fence} AND (created_at, id) < ({lastCreatedAt.Value}, {lastId.Value})")
                .AsNoTracking();
        }

        var entities = await query.OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id)
            .Take(limit).ToListAsync(cancellationToken).ConfigureAwait(false);
        return entities.Select(ToModel).ToList();
    }

    public Task<bool> IsSourceFrozenAsync(Guid id) =>
        _dbContext.UploadSourceSnapshots.AsNoTracking().AnyAsync(snapshot => snapshot.SourceUploadId == id && !_dbContext.SourceHandoffReceipts.Any(receipt => receipt.SnapshotId == snapshot.SnapshotId));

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

        entity.PendingModel = model;
        entity.Status = model.Status;
        entity.ImagePaths = JsonSerializer.Serialize(model.ImagePaths, JsonOptions);
        entity.ImageRotations = JsonSerializer.Serialize(model.ImageRotations, JsonOptions);
        entity.Comments = model.Comments;
        entity.ReturnReason = model.ReturnReason;
        entity.UpdatedAt = model.UpdatedAt;
        entity.Version = model.Version + 1;

        _dbContext.Entry(entity).Property(e => e.Version).OriginalValue = model.Version;
    }

    internal static ImageUploadRecordModel ToModel(ImageUploadRecordEntity entity)
    {
        return new ImageUploadRecordModel
        {
            Id = entity.Id,
            StudentId = entity.StudentId,
            Status = entity.Status,
            ImagePaths = ParseImagePaths(entity.ImagePaths),
            ImageRotations = ParseImageRotations(entity.ImageRotations),
            Comments = entity.Comments,
            ReturnReason = entity.ReturnReason,
            CreatedAt = entity.CreatedAt,
            UpdatedAt = entity.UpdatedAt,
            ContentRevision = entity.ContentRevision,
            Version = entity.Version
        };
    }

    private static List<ImagePathEntry> ParseImagePaths(string? rawImagePaths)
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
                var result = new List<ImagePathEntry>();
                foreach (var item in document.RootElement.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Object)
                    {
                        // New format: {"path":"...","type":"..."}
                        var path = item.TryGetProperty("path", out var pathProp) && pathProp.ValueKind == JsonValueKind.String
                            ? pathProp.GetString()
                            : null;
                        var type = item.TryGetProperty("type", out var typeProp) && typeProp.ValueKind == JsonValueKind.String
                            ? typeProp.GetString()
                            : "mistake";
                        if (!string.IsNullOrWhiteSpace(path))
                        {
                            var id = item.TryGetProperty("imageId", out var value) && value.ValueKind == JsonValueKind.String && value.TryGetGuid(out var parsed) ? (Guid?)parsed : null;
                            result.Add(new ImagePathEntry { Path = path, Type = type ?? "mistake", ImageId = id });
                        }
                    }
                    else if (item.ValueKind == JsonValueKind.String)
                    {
                        // Backward compatibility: plain string array ["path1", "path2"]
                        var path = item.GetString();
                        if (!string.IsNullOrWhiteSpace(path))
                        {
                            result.Add(new ImagePathEntry { Path = path, Type = "mistake" });
                        }
                    }
                }
                return result;
            }

            if (document.RootElement.ValueKind == JsonValueKind.String)
            {
                var singlePath = document.RootElement.GetString();
                return string.IsNullOrWhiteSpace(singlePath)
                    ? new()
                    : new List<ImagePathEntry> { new() { Path = singlePath, Type = "mistake" } };
            }
        }
        catch (JsonException)
        {
            // Backward compatibility: treat non-JSON content as a single path string.
        }

        return new List<ImagePathEntry> { new() { Path = rawImagePaths, Type = "mistake" } };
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
