using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;
using Ruoyu.Study.Student.Database.Entities;

namespace Ruoyu.Study.Student.Domain.Tests;

public class ImageUploadDomainServiceTests : TestBase
{
    private readonly ImageUploadDomainService _service;

    public ImageUploadDomainServiceTests()
    {
        _service = new ImageUploadDomainService(
            _imageUploadRecordRepository,
            _imageFingerprintRepository,
            _removalTombstoneRepository,
            _returnedRecordOperationRepository,
            _unitOfWork,
            _mockOssService.Object,
            _uploadAnalysisQueue,
            _mockImageUploadLogger.Object, new global::Ruoyu.Study.Student.Domain.Tests.TestSourceObjectProtection());
    }

    private async Task SeedUploadAsync(ImageUploadRecordModel record, List<byte[]> images)
    {
        record.Id = Guid.NewGuid();
        record.ImagePaths = images.Select((_, i) => new ImagePathEntry { Path = $"uploads/{record.StudentId}/{record.Id}/page-{i}.jpg" }).ToList();
        await _dbContext.SeedUploadAsync(record);
        await _imageFingerprintRepository.AddRangeAsync(images.Select((bytes, i) => new ImageFingerprintModel
        {
            Hash = ComputeSha256Hash(bytes), StudentId = record.StudentId, UploadRecordId = record.Id,
            ImageIndex = i, OssPath = record.ImagePaths[i].Path, CreatedAt = record.CreatedAt
        }).ToList());
        await _unitOfWork.SaveChangesAsync();
        // Operations under test that rewrite an image (for example rotation) upload the new bytes.
        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync((byte[] _, string fileName, string _, OssBucket _, string? folder) => $"uploads/{folder}/{fileName}");
    }

    [Fact]
    public async Task GetUploadRecordAsync_ShouldReturnRecord()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);

        var fetched = await _service.GetUploadRecordAsync(record.Id, "student-1");

        Assert.NotNull(fetched);
        Assert.Equal(record.Id, fetched.Id);
        Assert.Equal("student-1", fetched.StudentId);
    }

    [Fact]
    public async Task GetUploadRecordAsync_WithWrongStudentId_ShouldReturnNull()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);

        var fetched = await _service.GetUploadRecordAsync(record.Id, "student-2");

        Assert.Null(fetched);
    }

    [Fact]
    public async Task DeleteUploadRecordAsync_WhenPending_ShouldDelete()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);

        await SeedUploadAsync(record, images);

        var deleted = await _service.DeleteUploadRecordAsync(record.Id, "student-1");

        Assert.True(deleted);
        var fetched = await _service.GetUploadRecordAsync(record.Id, "student-1");
        Assert.Null(fetched);
    }

    [Fact]
    public async Task DeleteUploadRecordAsync_WhenProcessing_ShouldNotDelete()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);

        var entity = await _dbContext.ImageUploadRecords.FindAsync(record.Id);
        Assert.NotNull(entity);
        entity.Status = (int)UploadStatus.Processing;
        await _unitOfWork.SaveChangesAsync();

        var deleted = await _service.DeleteUploadRecordAsync(record.Id, "student-1");

        Assert.False(deleted);
    }

    [Fact]
    public async Task CheckImagesExistAsync_ShouldReturnCorrectResults()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var image1 = new byte[] { 1, 2, 3 };
        var image2 = new byte[] { 4, 5, 6 };
        var images = new List<byte[]> { image1, image2 };

        await SeedUploadAsync(record, images);

        var hash1 = ComputeSha256Hash(image1);
        var hash3 = "nonexistent_hash";

        var results = await _service.CheckImagesExistAsync("student-1", new List<string> { hash1, hash3 });

        Assert.Equal(2, results.Count);
        Assert.True(results[0].Exists);
        Assert.False(results[1].Exists);
    }

    [Fact]
    public async Task GetUploadRecordsAsync_ShouldReturnPagedResults()
    {
        for (int i = 0; i < 5; i++)
        {
            var record = new ImageUploadRecordModel
            {
                StudentId = "student-1"
            };
            var images = new List<byte[]> { new byte[] { (byte)(i + 1) } };

            await SeedUploadAsync(record, images);
        }

        var (items, totalCount) = await _service.GetUploadRecordsAsync("student-1", 0, 1, 3);

        Assert.Equal(5, totalCount);
        Assert.Equal(3, items.Count);
    }

    private static string ComputeSha256Hash(byte[] data)
    {
        var hashBytes = System.Security.Cryptography.SHA256.HashData(data);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    [Fact]
    public async Task DeleteUploadRecordAfterReviewAsync_ShouldNotDeleteWhenRecordHasRemainingImages()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 }, new byte[] { 4, 5, 6 } };

        await SeedUploadAsync(record, images);

        var entity = await _dbContext.ImageUploadRecords.FindAsync(record.Id);
        entity!.Status = (int)UploadStatus.Processing;
        await _unitOfWork.SaveChangesAsync();

        // Record has 2 images - should NOT be deleted
        var result = await _service.DeleteUploadRecordAfterReviewAsync(record.Id, "student-1");

        Assert.False(result);

        var existingRecord = await _service.GetUploadRecordAsync(record.Id, "student-1");
        Assert.NotNull(existingRecord);
    }

    [Fact]
    public async Task DeleteUploadRecordAfterReviewAsync_ShouldDeleteWhenNoRemainingImages()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);

        var entity = await _dbContext.ImageUploadRecords.FindAsync(record.Id);
        entity!.Status = (int)UploadStatus.Processing;
        entity!.ImagePaths = "[]"; // Simulate all images having been assigned/removed externally
        await _unitOfWork.SaveChangesAsync();

        var result = await _service.DeleteUploadRecordAfterReviewAsync(record.Id, "student-1");

        Assert.True(result);
    }

    [Fact]
    public async Task DeleteUploadRecordAfterReviewAsync_ShouldReturnTrueWhenRecordNotFound()
    {
        var result = await _service.DeleteUploadRecordAfterReviewAsync(Guid.NewGuid(), "nonexistent");

        Assert.True(result); // Idempotent - record doesn't exist, treat as success
    }

    [Fact]
    public async Task MarkUploadRecordAsReturnedAsync_ShouldMarkRecordAsReturned()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);

        var result = await _service.MarkUploadRecordAsReturnedAsync(
            record.Id,
            "student-1",
            "图片拍摄不清晰",
            "图片模糊，请重新拍摄");

        Assert.True(result);

        var updatedRecord = await _service.GetUploadRecordAsync(record.Id, "student-1");
        Assert.Equal((int)UploadStatus.Returned, updatedRecord!.Status);
        Assert.Equal("图片拍摄不清晰", updatedRecord.Comments);
        Assert.Equal("图片模糊，请重新拍摄", updatedRecord.ReturnReason);
    }

    [Fact]
    public async Task MarkUploadRecordAsReturnedAsync_WithoutReturnReason_ShouldKeepReturnReasonNull()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);

        // Call without returnReason (back-compat: existing callers that don't supply it).
        var result = await _service.MarkUploadRecordAsReturnedAsync(
            record.Id,
            "student-1",
            "test comment");

        Assert.True(result);

        var updatedRecord = await _service.GetUploadRecordAsync(record.Id, "student-1");
        Assert.Equal((int)UploadStatus.Returned, updatedRecord!.Status);
        Assert.Null(updatedRecord.ReturnReason);
    }

    [Fact]
    public async Task MarkUploadRecordAsReturnedAsync_ShouldFailWhenProcessing()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);

        var entity = await _dbContext.ImageUploadRecords.FindAsync(record.Id);
        entity!.Status = (int)UploadStatus.Processing;
        await _unitOfWork.SaveChangesAsync();

        var result = await _service.MarkUploadRecordAsReturnedAsync(
            record.Id,
            "student-1",
            "test comment");

        Assert.False(result);
    }

    [Fact]
    public async Task MarkUploadRecordAsReturnedAsync_ShouldReturnFalseWhenStudentIdMismatch()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);

        var result = await _service.MarkUploadRecordAsReturnedAsync(
            record.Id,
            "student-2",  // Different student
            "test comment");

        Assert.False(result);
    }

    private sealed class PartialReadStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) =>
            base.ReadAsync(buffer, offset, Math.Min(count, 1), ct);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) =>
            base.ReadAsync(buffer[..Math.Min(buffer.Length, 1)], ct);
    }

    [Fact]
    public async Task RemoveImageFromRecordAsync_WhenLastImage_ShouldDeleteRecord()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);
        
        var result = await _service.RemoveImageFromRecordAsync(
            record.Id,
            "student-1", 
            0);
        
        Assert.True(result.Success);
        Assert.True(result.RecordDeleted);
        Assert.Equal(0, result.RemainingImageCount);
        
        var deletedRecord = await _service.GetUploadRecordAsync(record.Id, "student-1");
        Assert.Null(deletedRecord);
    }

    [Fact]
    public async Task RotateUploadImageAsync_WhenImageRotated_ShouldUpdateRecord()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        // 创建一个简单的测试图像 (1x1 像素的黑色 JPEG)
        var testImageData = Convert.FromBase64String(
            "/9j/4AAQSkZJRgABAQEAYABgAAD/2wBDAAMCAgMCAgMDAwMEAwMEBQgFBQQEBQoHBwYIDAoMDAsKCwsNDhIQDQ4RDgsLEBYQERMUFRUVDA8XGBYUGBIUFRT/2wBDAQMEBAUEBQkFBQkUDQsNFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBT/wAARCAABAAEDAREAAhEBAxEB/8QAFAABAAAAAAAAAAAAAAAAAAAACf/EABQQAQAAAAAAAAAAAAAAAAAAAAD/xAAUAQEAAAAAAAAAAAAAAAAAAAAA/9oADAMBAAIRAxEAPwDEAAAAAAD/2Q==");
        var images = new List<byte[]> { testImageData };

        _mockOssService.Setup(x => x.DownloadAsync(It.IsAny<string>()))
            .ReturnsAsync(new MemoryStream(testImageData));
        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        await SeedUploadAsync(record, images);
        
        var result = await _service.RotateUploadImageAsync(
            record.Id,
            "student-1", 
            0, 
            90);
        
        Assert.True(result);
        
        var updatedRecord = await _service.GetUploadRecordAsync(record.Id, "student-1");
        Assert.NotNull(updatedRecord);
    }

    [Fact]
    public async Task RotateUploadImageAsync_WhenInvalidRotation_ShouldReturnFalse()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);
        
        var result = await _service.RotateUploadImageAsync(
            record.Id,
            "student-1", 
            0, 
            45);
        
        Assert.False(result);
    }

    [Fact]
    public async Task RotateUploadImageAsync_WhenImageIndexInvalid_ShouldReturnFalse()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);
        
        var result = await _service.RotateUploadImageAsync(
            record.Id,
            "student-1", 
            1, 
            90);
        
        Assert.False(result);
    }

    [Fact]
    public async Task RotateUploadImageAsync_WhenStudentIdMismatch_ShouldReturnFalse()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);

        var result = await _service.RotateUploadImageAsync(
            record.Id,
            "student-2",
            0,
            90);

        Assert.False(result);
    }

    [Fact]
    public async Task RotateImageAsync_WhenRecordNotFound_ShouldReturnFalse()
    {
        var result = await _service.RotateUploadImageAsync(Guid.NewGuid(), "student-1", 0, 90);

        Assert.False(result);
    }

    [Fact]
    public async Task RotateImageAsync_WhenImageIndexOutOfBounds_ShouldReturnFalse()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);

        var result = await _service.RotateUploadImageAsync(
            record.Id,
            "student-1",
            5,
            90);

        Assert.False(result);
    }

    [Fact]
    public async Task RotateImageAsync_WhenNegativeImageIndex_ShouldReturnFalse()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);

        var result = await _service.RotateUploadImageAsync(
            record.Id,
            "student-1",
            -1,
            90);

        Assert.False(result);
    }

    [Fact]
    public async Task RotateImageAsync_WhenRecordIsProcessing_ShouldReturnFalse()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);

        var entity = await _dbContext.ImageUploadRecords.FindAsync(record.Id);
        Assert.NotNull(entity);
        entity.Status = (int)UploadStatus.Processing;
        await _unitOfWork.SaveChangesAsync();

        var result = await _service.RotateUploadImageAsync(
            record.Id,
            "student-1",
            0,
            90);

        Assert.False(result);
    }

    // ============================================================
    // GetProcessingUploadRecordsAsync Tests
    // ============================================================

    [Fact]
    public async Task GetProcessingUploadRecordsAsync_WhenNoProcessingRecords_ShouldReturnEmpty()
    {
        // Seed a Pending record (not Processing)
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);

        var (items, totalCount) = await _service.GetProcessingUploadRecordsAsync(1, 10);

        Assert.Equal(0, totalCount);
        Assert.Empty(items);
    }

    [Fact]
    public async Task GetProcessingUploadRecordsAsync_WithProcessingRecords_ShouldReturnResults()
    {
        // Create a record and manually set it to Processing
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        await SeedUploadAsync(record, images);

        // Mark as Processing
        var entity = await _dbContext.ImageUploadRecords.FindAsync(record.Id);
        Assert.NotNull(entity);
        entity.Status = (int)UploadStatus.Processing;
        await _unitOfWork.SaveChangesAsync();

        var (items, totalCount) = await _service.GetProcessingUploadRecordsAsync(1, 10);

        Assert.Equal(1, totalCount);
        Assert.Single(items);
        Assert.Equal(record.Id, items[0].Id);
        Assert.Equal((int)UploadStatus.Processing, items[0].Status);
    }

    // ============================================================
    // RemoveProcessedImagesAsync Tests
    // ============================================================

    [Fact]
    public async Task RemoveProcessedImagesAsync_ShouldRemoveSomeImagesAndKeepRecord()
    {
        // Create a record with 2 images
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 }, new byte[] { 4, 5, 6 } };

        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        await SeedUploadAsync(record, images);
        Assert.Equal(2, record.ImagePaths.Count);

        // Remove only the first image
        var pathToRemove = record.ImagePaths[0].Path;
        var result = await _service.RemoveProcessedImagesAsync(
            record.Id,
            new List<string> { pathToRemove });

        Assert.True(result.Success);
        Assert.False(result.RecordDeleted);
        Assert.Equal(1, result.RemainingImageCount);

        // Verify the record still exists with 1 image
        var remaining = await _imageUploadRecordRepository.GetByIdAsync(record.Id);
        Assert.NotNull(remaining);
        Assert.Single(remaining.ImagePaths);
        Assert.NotEqual(pathToRemove, remaining.ImagePaths[0].Path);

        // REQ-DELETE-05: fingerprints must be preserved (images were migrated, not deleted from OSS).
        // Both fingerprints (for the removed image and the remaining image) must still exist.
        Assert.Equal(2, _dbContext.Set<ImageFingerprintEntity>().Count());
        Assert.True(await _imageFingerprintRepository.ExistsByOssPathAsync(pathToRemove));
        Assert.True(await _imageFingerprintRepository.ExistsByOssPathAsync(remaining.ImagePaths[0].Path));
    }

    [Fact]
    public async Task RemoveProcessedImagesAsync_ShouldRemoveAllImagesAndDeleteRecord()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        await SeedUploadAsync(record, images);

        var pathToRemove = record.ImagePaths[0].Path;
        var result = await _service.RemoveProcessedImagesAsync(
            record.Id,
            new List<string> { pathToRemove });

        Assert.True(result.Success);
        Assert.True(result.RecordDeleted);
        Assert.Equal(0, result.RemainingImageCount);

        // Verify the record is deleted
        var deleted = await _imageUploadRecordRepository.GetByIdAsync(record.Id);
        Assert.Null(deleted);

        // REQ-DELETE-05: fingerprint must be preserved (image was migrated to mistakes/, not deleted from OSS).
        // The fingerprint's upload_record_id is set to NULL by the DB foreign key (ON DELETE SET NULL),
        // but the fingerprint row itself remains for future dedup.
        Assert.Single(_dbContext.Set<ImageFingerprintEntity>());
        Assert.True(await _imageFingerprintRepository.ExistsByOssPathAsync(pathToRemove));
    }

    [Fact]
    public async Task RemoveProcessedImagesAsync_PreservesFingerprintForReconciliation()
    {
        var record = new ImageUploadRecordModel { StudentId = "student-1" };
        var imageBytes = new byte[] { 7, 8, 9, 10, 11 };

        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);

        // Step 1: initial upload
        await SeedUploadAsync(record, new List<byte[]> { imageBytes });
        var originalPath = record.ImagePaths[0].Path; // uploads/student-1/...
        Assert.StartsWith("uploads/", originalPath);

        // Step 2: simulate migration — original uploads/ object gone, mistakes/ object present.
        // The polling worker moves the object by swapping the uploads/ prefix for mistakes/.
        var migratedPath = "mistakes/" + originalPath["uploads/".Length..];
        _mockOssService.Setup(x => x.ObjectExistsAsync(originalPath)).ReturnsAsync(false);
        _mockOssService.Setup(x => x.ObjectExistsAsync(migratedPath)).ReturnsAsync(true);

        // Worker calls RemoveProcessedImagesAsync after migrating the OSS object.
        var removeResult = await _service.RemoveProcessedImagesAsync(
            record.Id,
            new List<string> { originalPath });
        Assert.True(removeResult.Success);
        Assert.True(removeResult.RecordDeleted);

        // Fingerprint must still be present, pointing at the old uploads/ path (lazy validation
        // will correct it on the next dedup hit).
        Assert.Single(_dbContext.Set<ImageFingerprintEntity>());
        Assert.True(await _imageFingerprintRepository.ExistsByOssPathAsync(originalPath));

        var fingerprint = Assert.Single(await _imageFingerprintRepository.GetByHashesAndStudentIdAsync([ComputeSha256Hash(imageBytes)], record.StudentId));
        Assert.True(await _service.ValidateAndUpdateFingerprintAsync(fingerprint));
        await _unitOfWork.SaveChangesAsync();

        // After lazy validation, the fingerprint's oss_path should be corrected to the mistakes/ path.
        Assert.True(await _imageFingerprintRepository.ExistsByOssPathAsync(migratedPath));
        Assert.False(await _imageFingerprintRepository.ExistsByOssPathAsync(originalPath));
    }

    [Fact]
    public async Task RemoveProcessedImagesAsync_WhenRecordNotFound_ShouldReturnNotSuccess()
    {
        var result = await _service.RemoveProcessedImagesAsync(
            Guid.NewGuid(),
            new List<string> { "uploads/nonexistent/path.jpg" });

        Assert.False(result.Success);
    }

    // ============================================================
    // Plan C: client_hashes passthrough tests (UT-46 ~ UT-49)
    // ============================================================

    // ============================================================
    // Lazy Validation & Reconciliation Tests (REQ-LAZY-01 ~ REQ-RECON-03)
    // ============================================================

    [Fact]
    public async Task FingerprintCleanup_OrphanedFingerprint_OssPathExists_ShouldKeep()
    {
        var fp = new ImageFingerprintModel
        {
            Hash = new string('b', 64),
            StudentId = "student-1",
            UploadRecordId = null, // orphan
            ImageIndex = 0,
            OssPath = "mistakes/student-1/img.jpg",
            CreatedAt = DateTimeOffset.UtcNow
        };
        await _imageFingerprintRepository.AddRangeAsync(new List<ImageFingerprintModel> { fp });
        await _unitOfWork.SaveChangesAsync();

        _mockOssService.Setup(x => x.ObjectExistsAsync(fp.OssPath)).ReturnsAsync(true);

        var kept = await _service.ValidateAndUpdateFingerprintAsync(fp);
        await _unitOfWork.SaveChangesAsync();

        Assert.True(kept);
        Assert.True(await _imageFingerprintRepository.ExistsByOssPathAsync(fp.OssPath));
    }

    [Fact]
    public async Task FingerprintCleanup_OrphanedFingerprint_OssPathNotExists_ButMistakesPrefixExists_ShouldUpdatePath()
    {
        var fp = new ImageFingerprintModel
        {
            Hash = new string('b', 64),
            StudentId = "student-1",
            UploadRecordId = null,
            ImageIndex = 0,
            OssPath = "uploads/student-1/img.jpg",
            CreatedAt = DateTimeOffset.UtcNow
        };
        await _imageFingerprintRepository.AddRangeAsync(new List<ImageFingerprintModel> { fp });
        await _unitOfWork.SaveChangesAsync();

        var newPath = "mistakes/student-1/img.jpg";
        _mockOssService.Setup(x => x.ObjectExistsAsync(fp.OssPath)).ReturnsAsync(false);
        _mockOssService.Setup(x => x.ObjectExistsAsync(newPath)).ReturnsAsync(true);

        var kept = await _service.ValidateAndUpdateFingerprintAsync(fp);
        await _unitOfWork.SaveChangesAsync();

        Assert.True(kept);
        Assert.Equal(newPath, fp.OssPath);
        Assert.True(await _imageFingerprintRepository.ExistsByOssPathAsync(newPath));
        Assert.False(await _imageFingerprintRepository.ExistsByOssPathAsync("uploads/student-1/img.jpg"));
    }

    [Fact]
    public async Task FingerprintCleanup_OrphanedFingerprint_AllPrefixesNotExist_ShouldDelete()
    {
        var fp = new ImageFingerprintModel
        {
            Hash = new string('b', 64),
            StudentId = "student-1",
            UploadRecordId = null,
            ImageIndex = 0,
            OssPath = "uploads/student-1/img.jpg",
            CreatedAt = DateTimeOffset.UtcNow
        };
        await _imageFingerprintRepository.AddRangeAsync(new List<ImageFingerprintModel> { fp });
        await _unitOfWork.SaveChangesAsync();

        _mockOssService.Setup(x => x.ObjectExistsAsync(It.IsAny<string>())).ReturnsAsync(false);

        var kept = await _service.ValidateAndUpdateFingerprintAsync(fp);
        await _unitOfWork.SaveChangesAsync();

        Assert.False(kept);
        Assert.False(await _imageFingerprintRepository.ExistsByOssPathAsync(fp.OssPath));
    }

}
