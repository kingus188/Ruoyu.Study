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
    private readonly IMistakeReferenceProvider _mistakeReferenceProvider;
    private readonly ILogger<OssAuditService> _logger;

    private const int MaxZombieObjectsPerBucket = 10000;

    public OssAuditService(
        IOssService ossService,
        IImageFingerprintRepository imageFingerprintRepository,
        IImageUploadRecordRepository uploadRecordRepository,
        IMistakeReferenceProvider mistakeReferenceProvider,
        ILogger<OssAuditService> logger)
    {
        _ossService = ossService;
        _imageFingerprintRepository = imageFingerprintRepository;
        _uploadRecordRepository = uploadRecordRepository;
        _mistakeReferenceProvider = mistakeReferenceProvider;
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

    public async Task<OssBucketAuditResult> AuditBucketAsync(OssBucket bucket)
    {
        var result = new OssBucketAuditResult
        {
            Bucket = bucket,
        };

        var ossObjects = await _ossService.ListObjectsWithBucketAsync(bucket);
        result.TotalObjects = ossObjects.Count;
        result.TotalSize = ossObjects.Sum(o => o.Size);

        _logger.LogDebug("存储桶 {Bucket} 找到 {Count} 个对象", bucket, ossObjects.Count);

        var allRegisteredPaths = await _imageFingerprintRepository.GetAllOssPathsAsync();
        var registeredPathSet = new HashSet<string>(allRegisteredPaths, StringComparer.OrdinalIgnoreCase);

        _logger.LogDebug("找到 {Count} 个已注册的 OSS 路径 (image_fingerprint)", registeredPathSet.Count);

        HashSet<string>? mistakePaths = null;
        try
        {
            mistakePaths = await _mistakeReferenceProvider.GetAllReferencedImagePathsAsync();
            _logger.LogDebug("找到 {Count} 个 Mistake 服务引用的 OSS 路径", mistakePaths.Count);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "无法获取 Mistake 服务的图片引用，跳过错题引用检查");
        }

        foreach (var ossObject in ossObjects)
        {
            var isZombie = !registeredPathSet.Contains(ossObject.ObjectPath)
                && (mistakePaths == null || !mistakePaths.Contains(ossObject.ObjectPath));
            ossObject.IsZombie = isZombie;

            if (isZombie && result.ZombieObjects.Count < MaxZombieObjectsPerBucket)
            {
                result.ZombieObjects.Add(ossObject);
                result.ZombieSize += ossObject.Size;
            }
        }

        if (result.ZombieObjects.Count >= MaxZombieObjectsPerBucket)
        {
            _logger.LogWarning("存储桶 {Bucket} 找到的僵尸文件数量超过限制 {Limit}，仅返回前 {ReturnedLimit} 个",
                bucket, MaxZombieObjectsPerBucket, MaxZombieObjectsPerBucket);
        }

        return result;
    }

    public async Task<bool> DeleteZombieObjectAsync(string objectPath)
    {
        if (await _imageFingerprintRepository.ExistsByOssPathAsync(objectPath))
        {
            _logger.LogWarning("尝试删除有效文件: {Path}", objectPath);
            return false;
        }

        try
        {
            var mistakePaths = await _mistakeReferenceProvider.GetAllReferencedImagePathsAsync();
            if (mistakePaths.Contains(objectPath))
            {
                _logger.LogWarning("尝试删除被错题引用的文件: {Path}", objectPath);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "无法获取 Mistake 服务的图片引用，为安全起见拒绝删除: {Path}", objectPath);
            return false;
        }

        var deleted = await _ossService.DeleteAsync(objectPath);
        if (deleted)
        {
            _logger.LogInformation("成功删除僵尸文件: {Path}", objectPath);
        }
        return deleted;
    }

    public async Task<int> DeleteZombieObjectsAsync(List<string> objectPaths)
    {
        HashSet<string>? mistakePaths = null;
        try
        {
            mistakePaths = await _mistakeReferenceProvider.GetAllReferencedImagePathsAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "无法获取 Mistake 服务的图片引用，为安全起见拒绝批量删除");
            return 0;
        }

        int totalDeleted = 0;
        const int batchSize = 100;

        for (int i = 0; i < objectPaths.Count; i += batchSize)
        {
            var batch = objectPaths.Skip(i).Take(batchSize).ToList();

            foreach (var path in batch)
            {
                if (!await _imageFingerprintRepository.ExistsByOssPathAsync(path)
                    && (mistakePaths == null || !mistakePaths.Contains(path)))
                {
                    if (await _ossService.DeleteAsync(path))
                    {
                        totalDeleted++;
                    }
                }
            }

            if (i + batchSize < objectPaths.Count)
            {
                _logger.LogDebug("已删除 {Deleted}/{Total} 个僵尸文件...", totalDeleted, objectPaths.Count);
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
            _logger.LogWarning("上传记录不存在: {RecordId}, 学生: {StudentId}", uploadRecordId, studentId);
            return false;
        }

        var existingPath = uploadRecord.ImagePaths.FirstOrDefault(p =>
            p.Equals(objectPath, StringComparison.OrdinalIgnoreCase));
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
            ImageIndex = uploadRecord.ImagePaths.Count - 1,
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
