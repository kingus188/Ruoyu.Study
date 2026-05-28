using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;

namespace Ruoyu.Study.Student.Domain.Services;

public enum UploadStatus
{
    Pending = 1,
    Processing = 2,
    Completed = 3,
    Failed = 4,
    Returned = 5
}

public class UploadImagesResult
{
    public bool Success { get; set; }
    public ImageUploadRecordModel? Record { get; set; }
    public List<DuplicateImageInfo> Duplicates { get; set; } = new();
}

public class RemoveImageFromRecordResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public bool RecordDeleted { get; set; }
    public int RemainingImageCount { get; set; }
}

public class UpdateClassificationResult
{
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public bool MistakeDispatched { get; set; }
    public string? DispatchErrorMessage { get; set; }
}

public class ImageUploadDomainService
{
    private readonly IImageUploadRecordRepository _uploadRecordRepository;
    private readonly IImageFingerprintRepository _imageFingerprintRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IOssService _ossService;
    private readonly IUploadAnalysisQueue _analysisQueue;
    private readonly IUploadDispatcher _uploadDispatcher;
    private readonly ILogger<ImageUploadDomainService> _logger;

    public ImageUploadDomainService(
        IImageUploadRecordRepository uploadRecordRepository,
        IImageFingerprintRepository imageFingerprintRepository,
        IUnitOfWork unitOfWork,
        IOssService ossService,
        IUploadAnalysisQueue analysisQueue,
        IUploadDispatcher uploadDispatcher,
        ILogger<ImageUploadDomainService> logger)
    {
        _uploadRecordRepository = uploadRecordRepository;
        _imageFingerprintRepository = imageFingerprintRepository;
        _unitOfWork = unitOfWork;
        _ossService = ossService;
        _analysisQueue = analysisQueue;
        _uploadDispatcher = uploadDispatcher;
        _logger = logger;
    }

    private static string ComputeSha256Hash(byte[] imageBytes)
    {
        var hashBytes = SHA256.HashData(imageBytes);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    public async Task<UploadImagesResult> UploadImagesAsync(ImageUploadRecordModel record, List<byte[]> images)
    {
        if (images != null && images.Count > 0)
        {
            var hashes = images.Select(ComputeSha256Hash).ToList();

            var seenHashes = new Dictionary<string, int>();
            for (int i = 0; i < hashes.Count; i++)
            {
                if (seenHashes.TryGetValue(hashes[i], out _))
                {
                    return new UploadImagesResult
                    {
                        Success = false,
                        Duplicates = new List<DuplicateImageInfo>
                        {
                            new()
                            {
                                ImageIndex = i,
                                UploadRecordId = Guid.Empty,
                                CreatedAt = DateTimeOffset.MinValue
                            }
                        }
                    };
                }
                seenHashes[hashes[i]] = i;
            }

            var existingFingerprints = await _imageFingerprintRepository.GetByHashesAndStudentIdAsync(hashes, record.StudentId);
            if (existingFingerprints.Count > 0)
            {
                var existingHashSet = existingFingerprints.Select(f => f.Hash).ToHashSet();
                var duplicates = new List<DuplicateImageInfo>();
                for (int i = 0; i < hashes.Count; i++)
                {
                    if (existingHashSet.Contains(hashes[i]))
                    {
                        var fp = existingFingerprints.First(f => f.Hash == hashes[i]);
                        duplicates.Add(new DuplicateImageInfo
                        {
                            ImageIndex = i,
                            UploadRecordId = fp.UploadRecordId,
                            CreatedAt = fp.CreatedAt
                        });
                    }
                }
                return new UploadImagesResult
                {
                    Success = false,
                    Duplicates = duplicates
                };
            }
        }

        List<string>? uploadedPaths = null;

        try
        {
            record.Id = Guid.NewGuid();
            record.Status = (int)UploadStatus.Pending;
            record.CreatedAt = DateTimeOffset.UtcNow;

            if (images != null && images.Count > 0)
            {
                var folder = BuildOssFolder(record.StudentId, record.Id);
                var imagePaths = new List<string>();
                var imageHashes = new List<string>();

                for (int i = 0; i < images.Count; i++)
                {
                    var fileName = $"upload_{i}.jpg";
                    var path = await _ossService.UploadAsync(images[i], fileName, "image/jpeg", OssBucket.Uploads, folder);
                    imagePaths.Add(path);
                    imageHashes.Add(ComputeSha256Hash(images[i]));
                }

                uploadedPaths = imagePaths;
                record.ImagePaths = imagePaths;

                var fingerprints = new List<ImageFingerprintModel>();
                for (int i = 0; i < imagePaths.Count; i++)
                {
                    fingerprints.Add(new ImageFingerprintModel
                    {
                        Id = Guid.NewGuid(),
                        Hash = imageHashes[i],
                        StudentId = record.StudentId,
                        UploadRecordId = record.Id,
                        ImageIndex = i,
                        OssPath = imagePaths[i],
                        CreatedAt = DateTimeOffset.UtcNow
                    });
                }
                await _imageFingerprintRepository.AddRangeAsync(fingerprints);
            }

            await _uploadRecordRepository.AddAsync(record);
            await _unitOfWork.SaveChangesAsync();

            _analysisQueue.Enqueue(record.Id);

            return new UploadImagesResult
            {
                Success = true,
                Record = record
            };
        }
        catch
        {
            if (uploadedPaths != null && uploadedPaths.Count > 0)
            {
                await SafeDeleteOssFilesAsync(uploadedPaths, "UploadImages rollback");
            }
            throw;
        }
    }

    public async Task<UploadImagesResult> UploadImagesFromStagingAsync(ImageUploadRecordModel record, List<string> stagingPaths)
    {
        var imageHashes = new List<string>();
        foreach (var stagingPath in stagingPaths)
        {
            using var stream = await _ossService.DownloadAsync(stagingPath);
            var bytes = new byte[stream.Length];
            await stream.ReadAsync(bytes, 0, bytes.Length);
            imageHashes.Add(ComputeSha256Hash(bytes));
        }

        var seenHashes = new Dictionary<string, int>();
        for (int i = 0; i < imageHashes.Count; i++)
        {
            if (seenHashes.TryGetValue(imageHashes[i], out _))
            {
                await SafeDeleteOssFilesAsync(stagingPaths, "UploadImagesFromStaging batch-dedup rollback");
                return new UploadImagesResult
                {
                    Success = false,
                    Duplicates = new List<DuplicateImageInfo>
                    {
                        new()
                        {
                            ImageIndex = i,
                            UploadRecordId = Guid.Empty,
                            CreatedAt = DateTimeOffset.MinValue
                        }
                    }
                };
            }
            seenHashes[imageHashes[i]] = i;
        }

        var existingFingerprints = await _imageFingerprintRepository.GetByHashesAndStudentIdAsync(imageHashes, record.StudentId);
        if (existingFingerprints.Count > 0)
        {
            await SafeDeleteOssFilesAsync(stagingPaths, "UploadImagesFromStaging dedup-fail rollback");
            var existingHashSet = existingFingerprints.Select(f => f.Hash).ToHashSet();
            var duplicates = new List<DuplicateImageInfo>();
            for (int i = 0; i < imageHashes.Count; i++)
            {
                if (existingHashSet.Contains(imageHashes[i]))
                {
                    var fp = existingFingerprints.First(f => f.Hash == imageHashes[i]);
                    duplicates.Add(new DuplicateImageInfo
                    {
                        ImageIndex = i,
                        UploadRecordId = fp.UploadRecordId,
                        CreatedAt = fp.CreatedAt
                    });
                }
            }
            return new UploadImagesResult
            {
                Success = false,
                Duplicates = duplicates
            };
        }

        List<string>? finalPaths = null;

        try
        {
            record.Id = Guid.NewGuid();
            record.Status = (int)UploadStatus.Pending;
            record.CreatedAt = DateTimeOffset.UtcNow;

            var folder = BuildOssFolder(record.StudentId, record.Id);
            var movedPaths = new List<string>();

            for (int i = 0; i < stagingPaths.Count; i++)
            {
                var destPath = $"uploads/{folder}/upload_{i}.jpg";
                await _ossService.CopyObjectAsync(stagingPaths[i], destPath);
                movedPaths.Add(destPath);
            }

            await SafeDeleteOssFilesAsync(stagingPaths, "UploadImagesFromStaging staging cleanup");

            finalPaths = movedPaths;
            record.ImagePaths = movedPaths;

            var fingerprints = new List<ImageFingerprintModel>();
            for (int i = 0; i < movedPaths.Count; i++)
            {
                fingerprints.Add(new ImageFingerprintModel
                {
                    Id = Guid.NewGuid(),
                    Hash = imageHashes[i],
                    StudentId = record.StudentId,
                    UploadRecordId = record.Id,
                    ImageIndex = i,
                    OssPath = movedPaths[i],
                    CreatedAt = DateTimeOffset.UtcNow
                });
            }
            await _imageFingerprintRepository.AddRangeAsync(fingerprints);

            await _uploadRecordRepository.AddAsync(record);
            await _unitOfWork.SaveChangesAsync();

            _analysisQueue.Enqueue(record.Id);

            return new UploadImagesResult
            {
                Success = true,
                Record = record
            };
        }
        catch
        {
            if (finalPaths != null && finalPaths.Count > 0)
            {
                await SafeDeleteOssFilesAsync(finalPaths, "UploadImagesFromStaging rollback");
            }
            throw;
        }
    }

    public async Task<ImageUploadRecordModel?> GetUploadRecordAsync(Guid id, string studentId)
    {
        return await _uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId);
    }

    public async Task<(List<ImageUploadRecordModel> Items, int TotalCount)> GetUploadRecordsAsync(
        string studentId, int status, int classification, int page, int pageSize)
    {
        if (page <= 0) page = 1;
        if (pageSize <= 0) pageSize = 10;
        if (pageSize > 100) pageSize = 100;

        return await _uploadRecordRepository.GetListAsync(studentId, status, classification, page, pageSize);
    }

    public async Task<bool> DeleteUploadRecordAsync(Guid id, string studentId, bool deleteOssFiles = true)
    {
        var record = await _uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId);
        if (record == null) return false;

        if (record.Status == (int)UploadStatus.Processing) return false;

        if (record.Status == (int)UploadStatus.Completed && record.Classification == (int)UploadClassification.Mistake) return false;

        var shouldDeleteOssFiles = deleteOssFiles;

        await _imageFingerprintRepository.RemoveByUploadRecordIdAsync(id);
        await _uploadRecordRepository.DeleteAsync(id);
        await _unitOfWork.SaveChangesAsync();

        if (shouldDeleteOssFiles && record.ImagePaths.Count > 0)
        {
            await SafeDeleteOssFilesAsync(record.ImagePaths, "DeleteUploadRecord");
        }

        return true;
    }

    public async Task<bool> DeleteUploadRecordAfterReviewAsync(Guid id, string studentId)
    {
        var record = await _uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId);
        if (record == null) return false;

        await _imageFingerprintRepository.RemoveByUploadRecordIdAsync(id);
        await _uploadRecordRepository.DeleteAsync(id);
        await _unitOfWork.SaveChangesAsync();

        return true;
    }

    public async Task<bool> MarkUploadRecordCompletedAsync(Guid id, string studentId, int classification = -1)
    {
        var record = await _uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId);
        if (record == null) return false;

        if (record.Status == (int)UploadStatus.Completed && classification < 0) return true;

        record.Status = (int)UploadStatus.Completed;
        if (classification >= 0) record.Classification = classification;
        record.UpdatedAt = DateTimeOffset.UtcNow;
        await _uploadRecordRepository.UpdateAsync(record);
        await _unitOfWork.SaveChangesAsync();

        return true;
    }

    public async Task<bool> ResetUploadRecordStatusAsync(Guid id, string studentId, UploadStatus targetStatus)
    {
        var record = await _uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId);
        if (record == null) return false;

        // 如果记录已经是 Completed 且是 Mistake 分类，不允许重新处理，避免重复生成错题
        if (record.Status == (int)UploadStatus.Completed && 
            record.Classification == (int)UploadClassification.Mistake && 
            targetStatus == UploadStatus.Pending)
        {
            _logger.LogWarning("Attempted to reset upload record {RecordId} that is already completed and classified as Mistake", id);
            return false;
        }

        record.Status = (int)targetStatus;
        record.UpdatedAt = DateTimeOffset.UtcNow;
        await _uploadRecordRepository.UpdateAsync(record);
        await _unitOfWork.SaveChangesAsync();

        if (targetStatus == UploadStatus.Pending)
        {
            _analysisQueue.Enqueue(id);
        }

        return true;
    }

    public async Task<UpdateClassificationResult> UpdateUploadRecordClassificationAsync(Guid id, string studentId, int classification, int subject, int grade)
    {
        var record = await _uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId);
        if (record == null)
        {
            return new UpdateClassificationResult
            {
                Success = false,
                ErrorMessage = "Upload record not found"
            };
        }

        _logger.LogInformation(
            "Updating classification for upload record {RecordId}: classification={Classification}, subject={Subject}, grade={Grade}, currentStatus={CurrentStatus}",
            id, classification, subject, grade, record.Status);

        record.Classification = classification;
        record.Subject = subject;
        record.Grade = grade;
        record.UpdatedAt = DateTimeOffset.UtcNow;

        bool mistakeDispatched = false;
        string? dispatchError = null;

        if (classification == (int)UploadClassification.Mistake && record.ImagePaths.Count > 0)
        {
            _logger.LogInformation("Dispatching upload record {RecordId} to mistake service with {ImageCount} images", id, record.ImagePaths.Count);
            try
            {
                mistakeDispatched = await _uploadDispatcher.DispatchToMistakeAsync(
                    studentId, subject, grade, record.ImagePaths, record.Comments, id.ToString());

                if (!mistakeDispatched)
                {
                    dispatchError = "Failed to dispatch to mistake service. The mistake record was not created.";
                    _logger.LogWarning("Dispatch to mistake service returned false for record {RecordId}", id);
                }
                else
                {
                    _logger.LogInformation("Successfully dispatched upload record {RecordId} to mistake service", id);
                }
            }
            catch (Exception ex)
            {
                dispatchError = $"Failed to dispatch to mistake service: {ex.Message}";
                _logger.LogWarning(ex, "Failed to dispatch to mistake service after manual classification: {RecordId}", id);
            }
        }
        else if (classification != (int)UploadClassification.Mistake)
        {
            _logger.LogInformation("Classification is not Mistake ({Classification}), skipping dispatch", classification);
        }
        else if (record.ImagePaths.Count == 0)
        {
            _logger.LogWarning("Upload record {RecordId} has no images, skipping dispatch", id);
        }

        record.Status = (int)UploadStatus.Completed;
        await _uploadRecordRepository.UpdateAsync(record);
        await _unitOfWork.SaveChangesAsync();

        _logger.LogInformation(
            "Upload record {RecordId} classification updated successfully: newStatus={NewStatus}, mistakeDispatched={MistakeDispatched}",
            id, record.Status, mistakeDispatched);

        return new UpdateClassificationResult
        {
            Success = true,
            MistakeDispatched = mistakeDispatched,
            DispatchErrorMessage = dispatchError
        };
    }

    public async Task<bool> MarkUploadRecordAsReturnedAsync(Guid id, string studentId, string comments)
    {
        var record = await _uploadRecordRepository.GetByIdAsync(id);
        if (record == null) return false;

        if (record.Status == (int)UploadStatus.Processing) return false;

        record.Status = (int)UploadStatus.Returned;
        record.Classification = (int)UploadClassification.Unknown;
        record.Comments = comments;
        record.UpdatedAt = DateTimeOffset.UtcNow;
        await _uploadRecordRepository.UpdateAsync(record);
        await _unitOfWork.SaveChangesAsync();

        return true;
    }

    public async Task<RemoveImageFromRecordResult> RemoveImageFromRecordAsync(Guid id, string studentId, int imageIndex)
    {
        var record = await _uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId);
        if (record == null)
        {
            return new RemoveImageFromRecordResult { Success = false, Message = "记录不存在" };
        }

        if (record.Status == (int)UploadStatus.Processing)
        {
            return new RemoveImageFromRecordResult { Success = false, Message = "记录正在处理中，无法删除图片" };
        }

        if (record.Status == (int)UploadStatus.Completed && record.Classification == (int)UploadClassification.Mistake)
        {
            return new RemoveImageFromRecordResult { Success = false, Message = "已关联错题的记录不能删除图片" };
        }

        if (imageIndex < 0 || imageIndex >= record.ImagePaths.Count)
        {
            return new RemoveImageFromRecordResult { Success = false, Message = "图片索引无效" };
        }

        var imagePath = record.ImagePaths[imageIndex];

        if (record.ImagePaths.Count <= 1)
        {
            await _imageFingerprintRepository.RemoveByUploadRecordIdAsync(id);
            await _uploadRecordRepository.DeleteAsync(id);
            await _unitOfWork.SaveChangesAsync();

            await SafeDeleteOssFileAsync(imagePath, "RemoveImageFromRecord-last-image");

            return new RemoveImageFromRecordResult
            {
                Success = true,
                Message = "已删除最后一张图片，记录已删除",
                RecordDeleted = true,
                RemainingImageCount = 0,
            };
        }

        record.ImagePaths.RemoveAt(imageIndex);
        record.UpdatedAt = DateTimeOffset.UtcNow;
        await _imageFingerprintRepository.RemoveByOssPathAsync(imagePath);
        await _uploadRecordRepository.UpdateAsync(record);
        await _unitOfWork.SaveChangesAsync();

        await SafeDeleteOssFileAsync(imagePath, "RemoveImageFromRecord");

        return new RemoveImageFromRecordResult
        {
            Success = true,
            Message = "图片已删除",
            RecordDeleted = false,
            RemainingImageCount = record.ImagePaths.Count,
        };
    }

    public async Task<List<ImageExistenceResult>> CheckImagesExistAsync(string studentId, List<string> imageHashes)
    {
        var existingFingerprints = await _imageFingerprintRepository.GetByHashesAndStudentIdAsync(imageHashes, studentId);
        var existingHashSet = existingFingerprints.Select(f => f.Hash).ToHashSet();

        var results = new List<ImageExistenceResult>();
        for (int i = 0; i < imageHashes.Count; i++)
        {
            var exists = existingHashSet.Contains(imageHashes[i]);
            var fp = exists ? existingFingerprints.First(f => f.Hash == imageHashes[i]) : null;
            results.Add(new ImageExistenceResult
            {
                ImageIndex = i,
                Exists = exists,
                UploadRecordId = fp?.UploadRecordId ?? Guid.Empty,
                CreatedAt = fp?.CreatedAt ?? DateTimeOffset.MinValue
            });
        }
        return results;
    }

    public async Task<UploadImagesResult> CreateReturnedRecordAsync(string studentId, List<string> imagePaths, string comments)
    {
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return new UploadImagesResult { Success = false };
        }

        if (imagePaths == null || imagePaths.Count == 0)
        {
            return new UploadImagesResult { Success = false };
        }

        try
        {
            var record = new ImageUploadRecordModel
            {
                Id = Guid.NewGuid(),
                StudentId = studentId,
                Status = (int)UploadStatus.Returned,
                ImagePaths = imagePaths,
                Comments = comments,
                CreatedAt = DateTimeOffset.UtcNow
            };

            var imageHashes = new List<string>();
            foreach (var path in imagePaths)
            {
                try
                {
                    using var stream = await _ossService.DownloadAsync(path);
                    var bytes = new byte[stream.Length];
                    await stream.ReadAsync(bytes, 0, bytes.Length);
                    imageHashes.Add(ComputeSha256Hash(bytes));
                }
                catch
                {
                    imageHashes.Add(Guid.NewGuid().ToString());
                }
            }

            var fingerprints = new List<ImageFingerprintModel>();
            for (int i = 0; i < imagePaths.Count; i++)
            {
                fingerprints.Add(new ImageFingerprintModel
                {
                    Id = Guid.NewGuid(),
                    Hash = imageHashes[i],
                    StudentId = studentId,
                    UploadRecordId = record.Id,
                    ImageIndex = i,
                    OssPath = imagePaths[i],
                    CreatedAt = DateTimeOffset.UtcNow
                });
            }
            await _imageFingerprintRepository.AddRangeAsync(fingerprints);

            await _uploadRecordRepository.AddAsync(record);
            await _unitOfWork.SaveChangesAsync();

            return new UploadImagesResult
            {
                Success = true,
                Record = record
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create returned record for student {StudentId}", studentId);
            return new UploadImagesResult { Success = false };
        }
    }

    public async Task<UploadImagesResult> AppendImagesToRecordAsync(
        Guid recordId, string studentId, List<string> stagingPaths)
    {
        var record = await _uploadRecordRepository.GetByIdAndStudentIdAsync(recordId, studentId);
        if (record == null)
        {
            return new UploadImagesResult { Success = false };
        }

        if (record.Status == (int)UploadStatus.Processing)
        {
            return new UploadImagesResult { Success = false };
        }

        var imageHashes = new List<string>();
        foreach (var stagingPath in stagingPaths)
        {
            using var stream = await _ossService.DownloadAsync(stagingPath);
            var bytes = new byte[stream.Length];
            await stream.ReadAsync(bytes, 0, bytes.Length);
            imageHashes.Add(ComputeSha256Hash(bytes));
        }

        var seenHashes = new Dictionary<string, int>();
        for (int i = 0; i < imageHashes.Count; i++)
        {
            if (seenHashes.TryGetValue(imageHashes[i], out _))
            {
                await SafeDeleteOssFilesAsync(stagingPaths, "AppendImages batch-dedup rollback");
                return new UploadImagesResult
                {
                    Success = false,
                    Duplicates = new List<DuplicateImageInfo>
                    {
                        new()
                        {
                            ImageIndex = i,
                            UploadRecordId = Guid.Empty,
                            CreatedAt = DateTimeOffset.MinValue
                        }
                    }
                };
            }
            seenHashes[imageHashes[i]] = i;
        }

        var existingFingerprints = await _imageFingerprintRepository.GetByHashesAndStudentIdAsync(imageHashes, studentId);
        if (existingFingerprints.Count > 0)
        {
            await SafeDeleteOssFilesAsync(stagingPaths, "AppendImages dedup-fail rollback");
            var existingHashSet = existingFingerprints.Select(f => f.Hash).ToHashSet();
            var duplicates = new List<DuplicateImageInfo>();
            for (int i = 0; i < imageHashes.Count; i++)
            {
                if (existingHashSet.Contains(imageHashes[i]))
                {
                    var fp = existingFingerprints.First(f => f.Hash == imageHashes[i]);
                    duplicates.Add(new DuplicateImageInfo
                    {
                        ImageIndex = i,
                        UploadRecordId = fp.UploadRecordId,
                        CreatedAt = fp.CreatedAt
                    });
                }
            }
            return new UploadImagesResult
            {
                Success = false,
                Duplicates = duplicates
            };
        }

        List<string>? finalPaths = null;

        try
        {
            var folder = BuildOssFolder(studentId, recordId);
            var startIndex = record.ImagePaths.Count;
            var movedPaths = new List<string>();

            for (int i = 0; i < stagingPaths.Count; i++)
            {
                var destPath = $"uploads/{folder}/upload_{startIndex + i}.jpg";
                await _ossService.CopyObjectAsync(stagingPaths[i], destPath);
                movedPaths.Add(destPath);
            }

            await SafeDeleteOssFilesAsync(stagingPaths, "AppendImages staging cleanup");

            finalPaths = movedPaths;
            record.ImagePaths.AddRange(movedPaths);
            record.UpdatedAt = DateTimeOffset.UtcNow;

            var fingerprints = new List<ImageFingerprintModel>();
            for (int i = 0; i < movedPaths.Count; i++)
            {
                fingerprints.Add(new ImageFingerprintModel
                {
                    Id = Guid.NewGuid(),
                    Hash = imageHashes[i],
                    StudentId = studentId,
                    UploadRecordId = recordId,
                    ImageIndex = startIndex + i,
                    OssPath = movedPaths[i],
                    CreatedAt = DateTimeOffset.UtcNow
                });
            }
            await _imageFingerprintRepository.AddRangeAsync(fingerprints);

            record.Status = (int)UploadStatus.Pending;
            record.UpdatedAt = DateTimeOffset.UtcNow;
            await _uploadRecordRepository.UpdateAsync(record);
            await _unitOfWork.SaveChangesAsync();

            _analysisQueue.Enqueue(recordId);

            return new UploadImagesResult
            {
                Success = true,
                Record = record
            };
        }
        catch
        {
            if (finalPaths != null && finalPaths.Count > 0)
            {
                await SafeDeleteOssFilesAsync(finalPaths, "AppendImages rollback");
            }
            throw;
        }
    }

    private static string BuildOssFolder(string studentId, Guid recordId)
    {
        var now = DateTimeOffset.UtcNow;
        return $"{studentId}/{now.Year}/{now.Month:D2}/{now.Day:D2}/{recordId}";
    }

    private async Task SafeDeleteOssFileAsync(string objectPath, string operation)
    {
        try
        {
            await _ossService.DeleteAsync(objectPath);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to delete OSS file '{ObjectPath}' during '{Operation}'. Manual cleanup may be required.", objectPath, operation);
        }
    }

    private async Task SafeDeleteOssFilesAsync(IEnumerable<string> objectPaths, string operation)
    {
        foreach (var path in objectPaths)
        {
            await SafeDeleteOssFileAsync(path, operation);
        }
    }

    public async Task<bool> RotateUploadImageAsync(Guid id, string studentId, int imageIndex, int rotation)
    {
        var record = await _uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId);
        if (record == null) return false;

        if (imageIndex < 0 || imageIndex >= record.ImagePaths.Count) return false;

        // 规范化旋转角度为 0, 90, 180, 270
        rotation = rotation % 360;
        if (rotation < 0) rotation += 360;
        if (rotation is not (0 or 90 or 180 or 270)) return false;

        if (rotation == 0)
        {
            // 旋转0度，直接返回成功
            return true;
        }

        // 下载、旋转、重新上传图片
        try
        {
            var oldPath = record.ImagePaths[imageIndex];
            using var stream = await _ossService.DownloadAsync(oldPath);
            using var image = await Image.LoadAsync(stream);

            // 旋转图片
            var rotateMode = rotation switch
            {
                90 => RotateMode.Rotate90,
                180 => RotateMode.Rotate180,
                270 => RotateMode.Rotate270,
                _ => RotateMode.None
            };

            if (rotateMode != RotateMode.None)
            {
                image.Mutate(x => x.Rotate(rotateMode));
            }

            // 将旋转后的图片保存到内存流
            using var outputStream = new MemoryStream();
            await image.SaveAsJpegAsync(outputStream);
            var imageBytes = outputStream.ToArray();

            // 重新上传图片（覆盖原路径）
            var folder = BuildOssFolder(studentId, id);
            var fileName = $"upload_{imageIndex}.jpg";
            var newPath = await _ossService.UploadAsync(imageBytes, fileName, "image/jpeg", OssBucket.Uploads, folder);

            // 删除旧图片（如果路径不同）
            if (newPath != oldPath)
            {
                try
                {
                    await _ossService.DeleteAsync(oldPath);
                }
                catch
                {
                    // 删除失败不影响继续
                }
            }

            // 更新图片路径和时间戳
            record.ImagePaths[imageIndex] = newPath;
            record.UpdatedAt = DateTimeOffset.UtcNow;

            // 删除旧指纹，添加新指纹
            if (!string.IsNullOrWhiteSpace(oldPath))
            {
                await _imageFingerprintRepository.RemoveByOssPathAsync(oldPath);
            }
            var newHash = ComputeSha256Hash(imageBytes);
            var newFingerprint = new ImageFingerprintModel
            {
                Id = Guid.NewGuid(),
                Hash = newHash,
                StudentId = studentId,
                UploadRecordId = id,
                ImageIndex = imageIndex,
                OssPath = newPath,
                CreatedAt = DateTimeOffset.UtcNow
            };
            await _imageFingerprintRepository.AddRangeAsync(new List<ImageFingerprintModel> { newFingerprint });

            // 更新记录
            await _uploadRecordRepository.UpdateAsync(record);
            await _unitOfWork.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to rotate image: RecordId={RecordId}, ImageIndex={ImageIndex}", id, imageIndex);
            return false;
        }
    }
}
