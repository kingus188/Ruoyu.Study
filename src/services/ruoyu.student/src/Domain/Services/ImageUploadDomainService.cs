using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Common.Constants;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Services;

public enum UploadStatus
{
    Pending = 1,
    Processing = 2,
    Returned = 5
}

public class RemoveImageFromRecordResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public bool RecordDeleted { get; set; }
    public int RemainingImageCount { get; set; }
}

public enum RemoveProcessedImagesErrorKind
{
    None = 0,
    UnknownRecord = 1
}

public class RemoveProcessedImagesResult
{
    public bool Success { get; set; }
    public bool RecordDeleted { get; set; }
    public int RemainingImageCount { get; set; }
    public RemoveProcessedImagesErrorKind ErrorKind { get; set; } = RemoveProcessedImagesErrorKind.None;
}

public enum SyntheticFingerprintReconcileOutcome
{
    Repaired = 0,
    SupersededByExistingRow = 1,
    DeletedUnreadableObject = 2
}

public class ImageUploadDomainService
{
    private readonly IImageUploadRecordRepository _uploadRecordRepository;
    private readonly IImageFingerprintRepository _imageFingerprintRepository;
    private readonly IUploadRecordRemovalTombstoneRepository _removalTombstoneRepository;
    private readonly IReturnedRecordOperationRepository _returnedRecordOperationRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IOssService _ossService;
    private readonly ISourceObjectProtection _sourceObjectProtection;
    private readonly IUploadAnalysisQueue _analysisQueue;
    private readonly ILogger<ImageUploadDomainService> _logger;

    public ImageUploadDomainService(
        IImageUploadRecordRepository uploadRecordRepository,
        IImageFingerprintRepository imageFingerprintRepository,
        IUploadRecordRemovalTombstoneRepository removalTombstoneRepository,
        IReturnedRecordOperationRepository returnedRecordOperationRepository,
        IUnitOfWork unitOfWork,
        IOssService ossService,
        IUploadAnalysisQueue analysisQueue,
        ILogger<ImageUploadDomainService> logger,
        ISourceObjectProtection sourceObjectProtection)
    {
        _uploadRecordRepository = uploadRecordRepository;
        _imageFingerprintRepository = imageFingerprintRepository;
        _removalTombstoneRepository = removalTombstoneRepository;
        _returnedRecordOperationRepository = returnedRecordOperationRepository;
        _unitOfWork = unitOfWork;
        _ossService = ossService;
        _analysisQueue = analysisQueue;
        _logger = logger;
        _sourceObjectProtection = sourceObjectProtection;
    }

    private static string ComputeSha256Hash(byte[] imageBytes)
    {
        var hashBytes = SHA256.HashData(imageBytes);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    // Lazy validation for a fingerprint hit. Returns true if the fingerprint points to a real
    // object in OSS (real duplicate); returns false if the object is gone everywhere (the
    // fingerprint is a zombie and is deleted). When the original oss_path is missing but the
    // object exists under another configured prefix (e.g. uploads/ -> mistakes/), the
    // fingerprint's oss_path is updated to the new location and treated as a real duplicate.
    // REQ-LAZY-01 ~ REQ-LAZY-05.
    internal async Task<bool> ValidateAndUpdateFingerprintAsync(ImageFingerprintModel fingerprint)
    {
        // Step 1: HEAD-check the recorded oss_path.
        if (await _ossService.ObjectExistsAsync(fingerprint.OssPath).ConfigureAwait(false))
        {
            return true;
        }

        // Step 2: original path missing — try each configured prefix with the same suffix.
        var suffix = TryStripPrefix(fingerprint.OssPath, out var currentPrefix);
        if (suffix == null)
        {
            // Could not determine current prefix; treat as zombie.
            await _imageFingerprintRepository.RemoveByOssPathAsync(fingerprint.OssPath).ConfigureAwait(false);
            return false;
        }

        foreach (var prefix in OssPathPrefixConstants.All)
        {
            if (string.Equals(prefix, currentPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            var candidatePath = prefix + suffix;
            if (await _ossService.ObjectExistsAsync(candidatePath).ConfigureAwait(false))
            {
                // Step 3: found under another prefix — update the fingerprint path, keep it.
                var oldPath = fingerprint.OssPath;
                await _imageFingerprintRepository.UpdateOssPathAsync(oldPath, candidatePath).ConfigureAwait(false);
                fingerprint.OssPath = candidatePath;
                return true;
            }
        }

        // Step 4: object gone everywhere — delete the zombie fingerprint.
        await _imageFingerprintRepository.RemoveByOssPathAsync(fingerprint.OssPath).ConfigureAwait(false);
        return false;
    }

    // Strips the first matching configured prefix from ossPath and returns the suffix plus the
    // matched prefix. Returns null if no configured prefix matches.
    private string? TryStripPrefix(string ossPath, out string matchedPrefix)
    {
        foreach (var prefix in OssPathPrefixConstants.All)
        {
            if (ossPath.StartsWith(prefix, StringComparison.Ordinal))
            {
                matchedPrefix = prefix;
                return ossPath[prefix.Length..];
            }
        }
        matchedPrefix = string.Empty;
        return null;
    }

    // Reconciles a legacy synthetic-hash fingerprint row: the pre-IKJFES
    // CreateReturnedRecordAsync fallback wrote Guid.NewGuid().ToString() into hash
    // when the object download failed, so the row can never match a real duplicate
    // upload. The object bytes are re-read to recompute the real SHA-256:
    //   - readable and no existing (real hash, student) row → row hash repaired in place;
    //   - readable but an existing row already holds (real hash, student) → the Guid
    //     row is deleted (one fingerprint per student+hash invariant);
    //   - unreadable/gone object → the row is deleted as a zombie (same disposition
    //     as the orphan reconciliation).
    // IKJFIW. realHashesRepairedInThisRun carries the (studentId, realHash) keys
    // repaired earlier in the same worker pass: pending unsaved changes are not
    // visible to SQL queries, so without it two Guid rows of the same student
    // pointing at identical bytes would both be repaired within one batch.
    internal async Task<SyntheticFingerprintReconcileOutcome> ReconcileSyntheticFingerprintAsync(
        ImageFingerprintModel fingerprint,
        HashSet<string>? realHashesRepairedInThisRun = null)
    {
        byte[] imageBytes;
        try
        {
            using var stream = await _ossService.DownloadAsync(fingerprint.OssPath).ConfigureAwait(false);
            imageBytes = new byte[stream.Length];
            await stream.ReadAsync(imageBytes, 0, imageBytes.Length).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Object {ObjectPath} behind a synthetic-hash fingerprint is unreadable; deleting the zombie row",
                fingerprint.OssPath);
            await _imageFingerprintRepository.RemoveByIdAsync(fingerprint.Id).ConfigureAwait(false);
            return SyntheticFingerprintReconcileOutcome.DeletedUnreadableObject;
        }

        var realHash = ComputeSha256Hash(imageBytes);
        var repairedEarlierInThisRun = realHashesRepairedInThisRun != null
            && realHashesRepairedInThisRun.Contains(BuildRealHashKey(fingerprint.StudentId, realHash));

        var existingRows = await _imageFingerprintRepository
            .GetByHashesAndStudentIdAsync(new List<string> { realHash }, fingerprint.StudentId)
            .ConfigureAwait(false);
        if (existingRows.Count > 0 || repairedEarlierInThisRun)
        {
            await _imageFingerprintRepository.RemoveByIdAsync(fingerprint.Id).ConfigureAwait(false);
            fingerprint.Hash = realHash;
            return SyntheticFingerprintReconcileOutcome.SupersededByExistingRow;
        }

        await _imageFingerprintRepository.UpdateHashAsync(fingerprint.Id, realHash).ConfigureAwait(false);
        fingerprint.Hash = realHash;
        realHashesRepairedInThisRun?.Add(BuildRealHashKey(fingerprint.StudentId, realHash));
        return SyntheticFingerprintReconcileOutcome.Repaired;
    }

    private static string BuildRealHashKey(string studentId, string hash) => $"{studentId}:{hash}";

    public async Task<ImageUploadRecordModel?> GetUploadRecordAsync(Guid id, string studentId)
    {
        return await _uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId);
    }

    public async Task<(List<ImageUploadRecordModel> Items, int TotalCount)> GetUploadRecordsAsync(
        string studentId, int status, int page, int pageSize)
    {
        if (page <= 0) page = 1;
        if (pageSize <= 0) pageSize = 10;
        if (pageSize > 100) pageSize = 100;

        return await _uploadRecordRepository.GetListAsync(studentId, status, page, pageSize);
    }

    public async Task<bool> DeleteUploadRecordAsync(Guid id, string studentId, bool deleteOssFiles = true)
    {
        var record = await _uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId);
        if (record == null) return false;

        await EnsureSourceEditableAsync(id);

        if (record.Status == (int)UploadStatus.Processing) return false;

        var shouldDeleteOssFiles = deleteOssFiles;

        // Fingerprint upload_record_id is set to NULL by the DB foreign key (ON DELETE SET NULL);
        // the fingerprint itself is preserved for lazy validation / reconciliation.
        await _uploadRecordRepository.DeleteAsync(id);
        await _unitOfWork.SaveChangesAsync();

        if (shouldDeleteOssFiles && record.ImagePaths.Count > 0)
        {
            await SafeDeleteOssFilesAsync(record.ImagePaths.Select(e => e.Path), "DeleteUploadRecord");
        }

        return true;
    }

    public async Task<bool> DeleteUploadRecordAfterReviewAsync(Guid id, string studentId)
    {
        var record = await _uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId);
        if (record == null) return true; // Already deleted, treat as success

        // If the record still has images, keep it - those images haven't been processed yet
        await EnsureSourceEditableAsync(id);

        if (record.ImagePaths != null && record.ImagePaths.Count > 0)
        {
            _logger.LogInformation(
                "Upload record {RecordId} still has {Count} remaining images after review, keeping record",
                id, record.ImagePaths.Count);
            return false;
        }

        // Fingerprint upload_record_id is set to NULL by the DB foreign key (ON DELETE SET NULL);
        // the fingerprint itself is preserved for lazy validation / reconciliation.
        await _uploadRecordRepository.DeleteAsync(id);
        await _unitOfWork.SaveChangesAsync();

        return true;
    }

    public async Task<bool> ResetUploadRecordStatusAsync(Guid id, string studentId, UploadStatus targetStatus)
    {
        var record = await _uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId);
        if (record == null) return false;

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

    public class RemoveImagesFromRecordResult
    {
        public bool Success { get; set; }
        public string? ErrorMessage { get; set; }
        public bool RecordDeleted { get; set; }
        public int RemainingImageCount { get; set; }
    }

    public async Task<RemoveImagesFromRecordResult> RemoveImagesFromRecordAsync(Guid id, string studentId, List<string> imagePathsToRemove)
    {
        var record = await _uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId);
        if (record == null)
        {
            return new RemoveImagesFromRecordResult
            {
                Success = false,
                ErrorMessage = "Record not found"
            };
        }

        await EnsureSourceEditableAsync(id);

        if (record.Status == (int)UploadStatus.Processing)
        {
            return new RemoveImagesFromRecordResult
            {
                Success = false,
                ErrorMessage = "Record is being processed"
            };
        }

        // Remove matching image path entries from the record (match by Path property)
        var remainingImagePaths = record.ImagePaths.Where(p => !imagePathsToRemove.Contains(p.Path)).ToList();
        var imagesToDelete = record.ImagePaths.Where(p => imagePathsToRemove.Contains(p.Path)).ToList();

        if (remainingImagePaths.Count == 0)
        {
            // No remaining images, delete the entire record
            await _imageFingerprintRepository.RemoveByUploadRecordIdAsync(id);
            await _uploadRecordRepository.DeleteAsync(id);
            await _unitOfWork.SaveChangesAsync();

            if (imagesToDelete.Count > 0)
            {
                await SafeDeleteOssFilesAsync(imagesToDelete.Select(e => e.Path), "RemoveImagesFromRecord");
            }

            return new RemoveImagesFromRecordResult
            {
                Success = true,
                RecordDeleted = true,
                RemainingImageCount = 0
            };
        }

        // Update the record with remaining images
        record.ImagePaths = remainingImagePaths;
        record.UpdatedAt = DateTimeOffset.UtcNow;

        // Remove related fingerprints
        foreach (var entry in imagesToDelete)
        {
            await _imageFingerprintRepository.RemoveByOssPathAsync(entry.Path);
        }

        await _uploadRecordRepository.UpdateAsync(record);
        await _unitOfWork.SaveChangesAsync();

        // Delete related OSS files
        if (imagesToDelete.Count > 0)
        {
            await SafeDeleteOssFilesAsync(imagesToDelete.Select(e => e.Path), "RemoveImagesFromRecord");
        }

        return new RemoveImagesFromRecordResult
        {
            Success = true,
            RecordDeleted = false,
            RemainingImageCount = remainingImagePaths.Count
        };
    }

    public async Task<bool> MarkUploadRecordAsReturnedAsync(Guid id, string studentId, string comments, string? returnReason = null)
    {
        var record = await _uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId);
        if (record == null) return false;

        // Only Processing records are rejected (per design doc 03-DESIGN.md L34, L43).
        if (record.Status == (int)UploadStatus.Processing) return false;

        record.Status = (int)UploadStatus.Returned;
        record.Comments = comments;
        // Persist teacher return reason only when provided; keep existing value otherwise.
        if (!string.IsNullOrEmpty(returnReason))
        {
            record.ReturnReason = returnReason;
        }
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
            return new RemoveImageFromRecordResult { Success = false, Message = "Record not found" };
        }

        await EnsureSourceEditableAsync(id);

        if (record.Status == (int)UploadStatus.Processing)
        {
            return new RemoveImageFromRecordResult { Success = false, Message = "Record is being processed, cannot delete images" };
        }

        if (imageIndex < 0 || imageIndex >= record.ImagePaths.Count)
        {
            return new RemoveImageFromRecordResult { Success = false, Message = "Invalid image index" };
        }

        var imageEntry = record.ImagePaths[imageIndex];

        if (record.ImagePaths.Count <= 1)
        {
            await _imageFingerprintRepository.RemoveByUploadRecordIdAsync(id);
            await _uploadRecordRepository.DeleteAsync(id);
            await _unitOfWork.SaveChangesAsync();

            await SafeDeleteOssFileAsync(imageEntry.Path, "RemoveImageFromRecord-last-image");

            return new RemoveImageFromRecordResult
            {
                Success = true,
                Message = "Last image deleted, record removed",
                RecordDeleted = true,
                RemainingImageCount = 0,
            };
        }

        record.ImagePaths.RemoveAt(imageIndex);
        record.UpdatedAt = DateTimeOffset.UtcNow;
        await _imageFingerprintRepository.RemoveByOssPathAsync(imageEntry.Path);
        await _uploadRecordRepository.UpdateAsync(record);
        await _unitOfWork.SaveChangesAsync();

        await SafeDeleteOssFileAsync(imageEntry.Path, "RemoveImageFromRecord");

        return new RemoveImageFromRecordResult
        {
            Success = true,
            Message = "Image deleted",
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

    public async Task<ReturnedRecordOperationModel?> GetReturnedReceiptAsync(string operationId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var operation = await _returnedRecordOperationRepository.GetByOperationIdAsync(operationId, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (operation == null) return null;

        // A receipt confirms the original committed payload, independently of the current record.
        if (!string.Equals(operation.OperationId, operationId, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(operation.StudentId) || operation.StudentId.Length > 36
            || operation.UploadRecordId == Guid.Empty
            || operation.CreatedAt == DateTimeOffset.MinValue || operation.CreatedAt == DateTimeOffset.MaxValue
            || operation.PayloadDigest == null || operation.PayloadDigest.Length != 64
            || operation.PayloadDigest.Any(character => character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
            throw new InvalidDataException("Stored returned receipt is incomplete.");

        return operation;
    }

    public async Task<ReturnedRecordOperationSummary?> GetReturnedRecordOperationAsync(string operationId)
    {
        if (string.IsNullOrWhiteSpace(operationId))
        {
            return null;
        }

        var operation = await _returnedRecordOperationRepository.GetByOperationIdAsync(operationId).ConfigureAwait(false);
        if (operation == null)
        {
            return null;
        }

        // The record may legitimately be gone afterwards (e.g. the student
        // re-uploaded and the returned record was consumed); the operation row
        // remains the terminal answer for "what did this operationId do".
        var record = await _uploadRecordRepository.GetByIdAsync(operation.UploadRecordId).ConfigureAwait(false);
        return new ReturnedRecordOperationSummary
        {
            OperationId = operation.OperationId,
            StudentId = operation.StudentId,
            UploadRecordId = operation.UploadRecordId,
            CreatedAt = operation.CreatedAt,
            Record = record
        };
    }

    private async Task EnsureSourceEditableAsync(Guid id)
    {
        if (await _uploadRecordRepository.IsSourceFrozenAsync(id)) throw new SourceFrozenException();
    }

    private static string NewImageFileName() => $"image_{Guid.NewGuid():N}.jpg";

    private void ObserveDeferredCleanup(Guid recordId, int? imageIndex, string path, string reason)
    {
        // A short identifier correlates observations without exposing object paths or content hashes.
        var objectId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)))[..12];
        _logger.LogWarning("Deferred OSS cleanup: RecordId={RecordId}, ImageIndex={ImageIndex}, Reason={Reason}, ObjectId={ObjectId}",
            recordId, imageIndex, reason, objectId);
    }

    private async Task PreserveOrCleanupCandidatesAsync(IEnumerable<string>? paths, bool commitAttempted, Guid recordId, string operation)
    {
        if (paths == null) return;
        foreach (var path in paths)
        {
            // SaveChanges may have committed before its response failed. Never infer rollback.
            if (commitAttempted)
            {
                ObserveDeferredCleanup(recordId, null, path, "CommitOutcomeNotConfirmed");
                continue;
            }
            try
            {
                if (!await _ossService.DeleteAsync(path))
                    ObserveDeferredCleanup(recordId, null, path, "UnpublishedCandidateCleanupRejected");
            }
            catch (Exception)
            {
                ObserveDeferredCleanup(recordId, null, path, "UnpublishedCandidateCleanupFailed:" + operation);
            }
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
            if (!await _sourceObjectProtection.DeleteIfUnreferencedAsync(objectPath, _ossService))
                ObserveDeferredCleanup(Guid.Empty, null, objectPath, "ProtectedObjectDeletionDeferred:" + operation);
        }
        catch (Exception)
        {
            ObserveDeferredCleanup(Guid.Empty, null, objectPath, "ObjectDeletionNotConfirmed:" + operation);
        }
    }

    private async Task SafeDeleteOssFilesAsync(IEnumerable<string> objectPaths, string operation)
    {
        foreach (var path in objectPaths)
        {
            await SafeDeleteOssFileAsync(path, operation);
        }
    }

    public async Task<(List<ImageUploadRecordModel> Items, int TotalCount)> GetProcessingUploadRecordsAsync(int page, int pageSize)
    {
        if (page <= 0) page = 1;
        if (pageSize <= 0) pageSize = 10;
        if (pageSize > 100) pageSize = 100;

        return await _uploadRecordRepository.GetByStatusPagedAsync(
            (int)UploadStatus.Processing, page, pageSize);
    }

    // Three-state removal protocol (IKJEY6):
    //  1. record exists            → existing removal logic (itself idempotent
    //     over already-removed paths); deleting the record writes a removal
    //     tombstone so later replays are answerable;
    //  2. record missing + tombstone → the removal already completed earlier
    //     (lost response or caller retry): idempotent success;
    //  3. record missing + no tombstone → unknown record: explicit failure
    //     classification for the caller to investigate instead of retrying.
    public async Task<RemoveProcessedImagesResult> RemoveProcessedImagesAsync(Guid recordId, List<string> imagePaths)
    {
        var record = await _uploadRecordRepository.GetByIdAsync(recordId);
        if (record == null)
        {
            var tombstone = await _removalTombstoneRepository.GetByRecordIdAsync(recordId).ConfigureAwait(false);
            if (tombstone != null)
            {
                _logger.LogInformation(
                    "RemoveProcessedImages: record {RecordId} already removed at {RemovedAt}; returning idempotent success (replay)",
                    recordId, tombstone.RemovedAt);
                return new RemoveProcessedImagesResult
                {
                    Success = true,
                    RecordDeleted = true,
                    RemainingImageCount = 0
                };
            }

            _logger.LogWarning(
                "RemoveProcessedImages: record {RecordId} not found and no removal tombstone exists; reporting unknown record",
                recordId);
            return new RemoveProcessedImagesResult
            {
                Success = false,
                ErrorKind = RemoveProcessedImagesErrorKind.UnknownRecord
            };
        }

        await EnsureSourceEditableAsync(recordId);

        var remainingImagePaths = record.ImagePaths.Where(p => !imagePaths.Contains(p.Path)).ToList();
        var imagesToDelete = record.ImagePaths.Where(p => imagePaths.Contains(p.Path)).ToList();

        // REQ-DELETE-05: This method is called by UploadPollingWorker (mistake service) AFTER
        // images have been migrated from uploads/ to mistakes/ via CopyObject + Delete. The
        // images still exist in OSS at the new mistakes/ path, so fingerprints MUST be preserved
        // to keep dedup working. Only the upload record is removed; fingerprints' upload_record_id
        // is set to NULL by the DB foreign key (ON DELETE SET NULL). The fingerprints' oss_path
        // still points to the old uploads/ path and is later corrected to mistakes/ by lazy
        // validation (REQ-LAZY-01~05) or the reconciliation worker (REQ-RECON-01~03).
        if (remainingImagePaths.Count == 0)
        {
            await _removalTombstoneRepository.AddAsync(new UploadRecordRemovalTombstoneModel
            {
                RecordId = recordId,
                RemovedAt = DateTimeOffset.UtcNow,
                RemovedImageCount = record.ImagePaths.Count
            });
            await _uploadRecordRepository.DeleteAsync(recordId);
            await _unitOfWork.SaveChangesAsync();

            if (imagesToDelete.Count > 0)
            {
                // Idempotent no-op: OSS objects have already been migrated away from uploads/.
                await SafeDeleteOssFilesAsync(imagesToDelete.Select(e => e.Path), "RemoveProcessedImages");
            }

            return new RemoveProcessedImagesResult
            {
                Success = true,
                RecordDeleted = true,
                RemainingImageCount = 0
            };
        }

        record.ImagePaths = remainingImagePaths;
        record.UpdatedAt = DateTimeOffset.UtcNow;

        await _uploadRecordRepository.UpdateAsync(record);
        await _unitOfWork.SaveChangesAsync();

        if (imagesToDelete.Count > 0)
        {
            // Idempotent no-op: OSS objects have already been migrated away from uploads/.
            await SafeDeleteOssFilesAsync(imagesToDelete.Select(e => e.Path), "RemoveProcessedImages");
        }

        return new RemoveProcessedImagesResult
        {
            Success = true,
            RecordDeleted = false,
            RemainingImageCount = remainingImagePaths.Count
        };
    }

    public async Task<bool> RotateUploadImageAsync(Guid id, string studentId, int imageIndex, int rotation)
    {
        var record = await _uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId);
        if (record == null) return false;

        if (imageIndex < 0 || imageIndex >= record.ImagePaths.Count) return false;

        // Normalize rotation to 0, 90, 180 or 270.
        rotation = rotation % 360;
        if (rotation < 0) rotation += 360;
        if (rotation is not (0 or 90 or 180 or 270)) return false;

        if (rotation == 0)
        {
            // A valid zero-degree rotation performs no writes.
            return true;
        }

        await EnsureSourceEditableAsync(id);

        if (record.Status == (int)UploadStatus.Processing) return false;

        var oldPath = record.ImagePaths[imageIndex].Path;
        string? newPath = null;
        var commitAttempted = false;
        try
        {
            using var stream = await _ossService.DownloadAsync(oldPath);
            using var image = await GuardedImageDecoder.LoadAsync(stream);

            image.Rotate(rotation);
            var imageBytes = image.ToJpeg();

            // Copy-on-write: allocate a new key before replacing the database reference.
            var folder = BuildOssFolder(studentId, id);
            newPath = await _ossService.UploadAsync(imageBytes, NewImageFileName(), "image/jpeg", OssBucket.Uploads, folder);

            // Update image path and timestamp
            record.ImagePaths[imageIndex].Path = newPath;
            record.UpdatedAt = DateTimeOffset.UtcNow;

            // Remove old fingerprint, add new fingerprint
            if (!string.IsNullOrWhiteSpace(oldPath))
            {
                await _imageFingerprintRepository.RemoveByUploadRecordAndOssPathAsync(id, oldPath);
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

            // Publish the record and fingerprint together.
            await _uploadRecordRepository.UpdateAsync(record);
            commitAttempted = true;
            await _unitOfWork.SaveChangesAsync();
            ObserveDeferredCleanup(id, imageIndex, oldPath, "OldObjectMayHaveInflightReferences");
            return true;
        }
        catch (Exception ex)
        {
            _unitOfWork.DiscardChanges();
            await PreserveOrCleanupCandidatesAsync(newPath == null ? null : new[] { newPath }, commitAttempted, id, "RotateImage");
            if (ex is SourceFrozenException) throw;
            _logger.LogError(ex, "Failed to rotate image: RecordId={RecordId}, ImageIndex={ImageIndex}", id, imageIndex);
            return false;
        }
    }

}
