using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Services;

public class OssAuditService
{
    private readonly IOssService _ossService;
    private readonly IImageFingerprintRepository _imageFingerprintRepository;
    private readonly IImageUploadRecordRepository _uploadRecordRepository;
    private readonly ILogger<OssAuditService> _logger;
    private const int BatchSize = 1000;
    private const int MaxZombieObjectsPerBucket = 10000;

    public OssAuditService(
        IOssService ossService,
        IImageFingerprintRepository imageFingerprintRepository,
        IImageUploadRecordRepository uploadRecordRepository,
        ILogger<OssAuditService> logger)
    {
        _ossService = ossService;
        _imageFingerprintRepository = imageFingerprintRepository;
        _uploadRecordRepository = uploadRecordRepository;
        _logger = logger;
    }

    public async Task<OssAuditResult> AuditAllBucketsAsync()
    {
        var result = new OssAuditResult
        {
            AuditTime = DateTimeOffset.UtcNow
        };

        var buckets = new[]
        {
            OssBucket.Mistakes,
            OssBucket.Uploads,
            OssBucket.Questions
        };

        foreach (var bucket in buckets)
        {
            _logger.LogInformation("开始审计存储桶: {Bucket}", bucket);
            var bucketResult = await AuditBucketAsync(bucket);
            result.BucketResults.Add(bucketResult);
            _logger.LogInformation("存储桶 {Bucket} 审计完成: 总计 {Total}, 僵尸 {Zombie}", 
                bucket, bucketResult.TotalObjects, bucketResult.ZombieObjects.Count);
        }

        return result;
    }

    public async Task<OssBucketAuditResult> AuditBucketAsync(OssBucket bucket, int? maxZombies = null)
    {
        var maxZombieLimit = maxZombies ?? MaxZombieObjectsPerBucket;
        var registeredPathSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new OssBucketAuditResult
        {
            Bucket = bucket,
        };

        int processedCount = 0;
        int pageNumber = 1;
        bool hasMoreObjects = true;

        while (hasMoreObjects && registeredPathSet.Count < 1_000_000)
        {
            var ossObjects = await _ossService.ListObjectsWithBucketAsync(bucket, page: pageNumber, pageSize: BatchSize);
            
            if (ossObjects.Count == 0)
            {
                hasMoreObjects = false;
                break;
            }

            result.TotalObjects += ossObjects.Count;
            result.TotalSize += ossObjects.Sum(o => o.Size);
            processedCount += ossObjects.Count;

            if (processedCount % 10_000 == 0)
            {
                _logger.LogDebug("已处理 {Count} 个对象...", processedCount);
            }

            var ossPaths = ossObjects.Select(o => o.ObjectPath).ToList();
            
            await LoadMissingPathsAsync(registeredPathSet, ossPaths);

            foreach (var ossObject in ossObjects)
            {
                var isZombie = !registeredPathSet.Contains(ossObject.ObjectPath);
                ossObject.IsZombie = isZombie;

                if (isZombie && result.ZombieObjects.Count < maxZombieLimit)
                {
                    result.ZombieObjects.Add(ossObject);
                    result.ZombieSize += ossObject.Size;
                }
            }

            hasMoreObjects = ossObjects.Count == BatchSize;
            pageNumber++;

            registeredPathSet.TrimExcess();
        }

        if (result.TotalObjects > processedCount)
        {
            _logger.LogWarning("存储桶 {Bucket} 对象数量超过处理限制，已处理 {Processed}/{Total}", 
                bucket, processedCount, result.TotalObjects);
        }

        return result;
    }

    private async Task LoadMissingPathsAsync(HashSet<string> registeredPathSet, List<string> ossPaths)
    {
        var missingPaths = ossPaths.Where(p => !registeredPathSet.Contains(p)).ToList();
        
        if (missingPaths.Count == 0) return;

        var existingPaths = new List<string>();
        foreach (var path in missingPaths)
        {
            if (await _imageFingerprintRepository.ExistsByOssPathAsync(path))
            {
                existingPaths.Add(path);
            }
        }

        foreach (var path in existingPaths)
        {
            registeredPathSet.Add(path);
        }
    }

    public async Task<bool> DeleteZombieObjectAsync(string objectPath)
    {
        if (await _imageFingerprintRepository.ExistsByOssPathAsync(objectPath))
        {
            _logger.LogWarning("尝试删除有效文件: {Path}", objectPath);
            return false;
        }

        var deleted = await _ossService.DeleteAsync(objectPath);
        if (deleted)
        {
            _logger.LogInformation("成功删除僵尸文件: {Path}", objectPath);
        }
        return deleted;
    }

    public async Task<int> DeleteZombieObjectsAsync(List<string> objectPaths, int batchSize = 100)
    {
        int totalDeleted = 0;
        var pathsToCheck = objectPaths.ToList();

        for (int i = 0; i < pathsToCheck.Count; i += batchSize)
        {
            var batch = pathsToCheck.Skip(i).Take(batchSize).ToList();
            
            foreach (var path in batch)
            {
                if (!await _imageFingerprintRepository.ExistsByOssPathAsync(path))
                {
                    if (await _ossService.DeleteAsync(path))
                    {
                        totalDeleted++;
                    }
                }
            }

            if (i + batchSize < pathsToCheck.Count)
            {
                _logger.LogDebug("已删除 {Deleted}/{Total} 个僵尸文件...", totalDeleted, pathsToCheck.Count);
            }
        }

        _logger.LogInformation("批量删除完成: 成功删除 {Count} 个僵尸文件", totalDeleted);
        return totalDeleted;
    }

    public async Task<bool> AssignZombieImageToRecordAsync(string objectPath, string studentId, Guid uploadRecordId, string imageHash)
    {
        if (await _imageFingerprintRepository.ExistsByOssPathAsync(objectPath))
        {
            _logger.LogWarning("尝试分配已存在的文件: {Path}", objectPath);
            return false;
        }

        var uploadRecord = await _uploadRecordRepository.GetByIdAndStudentIdAsync(uploadRecordId, studentId);
        if (uploadRecord == null)
        {
            _logger.LogWarning("上传记录不存在: {RecordId}, Student: {StudentId}", uploadRecordId, studentId);
            return false;
        }

        var currentImageCount = uploadRecord.ImagePaths.Count;

        var existingPath = uploadRecord.ImagePaths.FirstOrDefault(p => p.Equals(objectPath, StringComparison.OrdinalIgnoreCase));
        if (existingPath != null)
        {
            _logger.LogWarning("图片已在上传记录中: {Path}", objectPath);
            return false;
        }

        uploadRecord.ImagePaths.Add(objectPath);
        uploadRecord.UpdatedAt = DateTimeOffset.UtcNow;

        var fingerprint = new ImageFingerprintModel
        {
            Hash = imageHash,
            StudentId = studentId,
            UploadRecordId = uploadRecordId,
            ImageIndex = currentImageCount,
            OssPath = objectPath,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await _uploadRecordRepository.UpdateAsync(uploadRecord);
        await _imageFingerprintRepository.AddRangeAsync(new List<ImageFingerprintModel> { fingerprint });

        _logger.LogInformation("成功分配僵尸文件到上传记录: {Path} -> {RecordId}", objectPath, uploadRecordId);
        return true;
    }
}

public class OssAuditResult
{
    public DateTimeOffset AuditTime { get; set; }
    public List<OssBucketAuditResult> BucketResults { get; set; } = new();
    public int TotalZombieObjects => BucketResults.Sum(r => r.ZombieObjects.Count);
    public long TotalZombieSize => BucketResults.Sum(r => r.ZombieSize);
}

public class OssBucketAuditResult
{
    public OssBucket Bucket { get; set; }
    public int TotalObjects { get; set; }
    public long TotalSize { get; set; }
    public List<OssObjectInfo> ZombieObjects { get; set; } = new();
    public long ZombieSize { get; set; }
}
