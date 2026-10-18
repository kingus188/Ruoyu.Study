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

    [Fact]
    public async Task UploadImagesAsync_ShouldUploadAndSaveToDb()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1",
            Comments = "test upload"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var result = await _service.UploadImagesAsync(record, images);

        Assert.True(result.Success);
        Assert.NotNull(result.Record);
        Assert.NotEqual(Guid.Empty, result.Record.Id);
        Assert.Equal((int)UploadStatus.Pending, result.Record.Status);
        Assert.Single(result.Record.ImagePaths);
        Assert.Empty(result.Duplicates);
    }

    [Fact]
    public async Task UploadImagesAsync_WhenOssUploadFailsOnSecondImage_ShouldRollbackFirstImage()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 }, new byte[] { 4, 5, 6 } };

        int callCount = 0;
        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync(() =>
            {
                callCount++;
                if (callCount == 1) return "uploads/student-1/2026/05/03/record/upload_0.jpg";
                throw new Exception("OSS upload failed");
            });

        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        await Assert.ThrowsAsync<Exception>(() => _service.UploadImagesAsync(record, images));

        // Verify the first uploaded file was cleaned up
        _mockOssService.Verify(x => x.DeleteAsync("uploads/student-1/2026/05/03/record/upload_0.jpg"), Times.Once);
    }

    [Fact]
    public async Task UploadImagesAsync_WhenSameImageInBatch_ShouldReturnDuplicate()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var sameImage = new byte[] { 1, 2, 3 };
        var images = new List<byte[]> { sameImage, sameImage };

        var result = await _service.UploadImagesAsync(record, images);

        Assert.False(result.Success);
        Assert.NotEmpty(result.Duplicates);
    }

    [Fact]
    public async Task UploadImagesAsync_WhenImageAlreadyExistsInDb_ShouldReturnDuplicates()
    {
        var existingRecord = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var existingImage = new byte[] { 1, 2, 3 };
        var existingImages = new List<byte[]> { existingImage };

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        await _service.UploadImagesAsync(existingRecord, existingImages);

        var newRecord = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var newImages = new List<byte[]> { existingImage };

        var result = await _service.UploadImagesAsync(newRecord, newImages);

        Assert.False(result.Success);
        Assert.NotEmpty(result.Duplicates);
        Assert.NotEqual(Guid.Empty, result.Duplicates[0].UploadRecordId);
    }

    [Fact]
    public async Task GetUploadRecordAsync_ShouldReturnRecord()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);

        var fetched = await _service.GetUploadRecordAsync(uploadResult.Record!.Id, "student-1");

        Assert.NotNull(fetched);
        Assert.Equal(uploadResult.Record.Id, fetched.Id);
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);

        var fetched = await _service.GetUploadRecordAsync(uploadResult.Record!.Id, "student-2");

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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");
        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);

        var uploadResult = await _service.UploadImagesAsync(record, images);

        var deleted = await _service.DeleteUploadRecordAsync(uploadResult.Record!.Id, "student-1");

        Assert.True(deleted);
        var fetched = await _service.GetUploadRecordAsync(uploadResult.Record.Id, "student-1");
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);

        var entity = await _dbContext.ImageUploadRecords.FindAsync(uploadResult.Record!.Id);
        Assert.NotNull(entity);
        entity.Status = (int)UploadStatus.Processing;
        await _unitOfWork.SaveChangesAsync();

        var deleted = await _service.DeleteUploadRecordAsync(uploadResult.Record.Id, "student-1");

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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync((byte[] data, string fn, string ct, OssBucket b, string? f) => $"uploads/{fn}");

        await _service.UploadImagesAsync(record, images);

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

            _mockOssService.Setup(x => x.UploadAsync(
                    It.IsAny<byte[]>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<OssBucket>(),
                    It.IsAny<string?>()))
                .ReturnsAsync($"uploads/upload_{i}.jpg");

            await _service.UploadImagesAsync(record, images);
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync((byte[] data, string fileName, string contentType, OssBucket bucket, string? folder) =>
                $"uploads/student-1/2026/05/03/record/upload_{fileName}");

        var uploadResult = await _service.UploadImagesAsync(record, images);

        var entity = await _dbContext.ImageUploadRecords.FindAsync(uploadResult.Record!.Id);
        entity!.Status = (int)UploadStatus.Processing;
        await _unitOfWork.SaveChangesAsync();

        // Record has 2 images - should NOT be deleted
        var result = await _service.DeleteUploadRecordAfterReviewAsync(uploadResult.Record!.Id, "student-1");

        Assert.False(result);

        var existingRecord = await _service.GetUploadRecordAsync(uploadResult.Record.Id, "student-1");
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);

        var entity = await _dbContext.ImageUploadRecords.FindAsync(uploadResult.Record!.Id);
        entity!.Status = (int)UploadStatus.Processing;
        entity!.ImagePaths = "[]"; // Simulate all images having been assigned/removed externally
        await _unitOfWork.SaveChangesAsync();

        var result = await _service.DeleteUploadRecordAfterReviewAsync(uploadResult.Record!.Id, "student-1");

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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);

        var result = await _service.MarkUploadRecordAsReturnedAsync(
            uploadResult.Record!.Id,
            "student-1",
            "图片拍摄不清晰",
            "图片模糊，请重新拍摄");

        Assert.True(result);

        var updatedRecord = await _service.GetUploadRecordAsync(uploadResult.Record.Id, "student-1");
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);

        // Call without returnReason (back-compat: existing callers that don't supply it).
        var result = await _service.MarkUploadRecordAsReturnedAsync(
            uploadResult.Record!.Id,
            "student-1",
            "test comment");

        Assert.True(result);

        var updatedRecord = await _service.GetUploadRecordAsync(uploadResult.Record.Id, "student-1");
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);

        var entity = await _dbContext.ImageUploadRecords.FindAsync(uploadResult.Record!.Id);
        entity!.Status = (int)UploadStatus.Processing;
        await _unitOfWork.SaveChangesAsync();

        var result = await _service.MarkUploadRecordAsReturnedAsync(
            uploadResult.Record.Id,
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);

        var result = await _service.MarkUploadRecordAsReturnedAsync(
            uploadResult.Record!.Id,
            "student-2",  // Different student
            "test comment");

        Assert.False(result);
    }



    [Fact]
    public async Task UploadImagesFromStagingAsync_ShouldUploadFromStaging()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        
        _mockOssService.Setup(x => x.DownloadAsync(It.IsAny<string>()))
            .ReturnsAsync(new MemoryStream(new byte[] { 1, 2, 3 }));
        _mockOssService.Setup(x => x.CopyObjectAsync(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);

        var result = await _service.UploadImagesFromStagingAsync(
            record, 
            new List<string> { "uploads/staging/part1/upload.jpg" });
        
        Assert.True(result.Success);
        Assert.NotNull(result.Record);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DownloadedImageHash_IncludesAllBytesWhenStreamReturnsPartialReadsAsync(bool returned)
    {
        byte[] bytes = [1, 2, 3, 4, 5];
        _mockOssService.Setup(x => x.DownloadAsync(It.IsAny<string>()))
            .ReturnsAsync(() => new PartialReadStream(bytes));
        _mockOssService.Setup(x => x.CopyObjectAsync(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);

        if (returned)
        {
            var result = await _service.CreateReturnedRecordAsync(
                "student-1", [new() { Path = "uploads/old/image.jpg", Type = "mistake" }],
                "Retry", "Review requested");
            Assert.Equal(ReturnedRecordOperationOutcome.Created, result.Outcome);
        }
        else
        {
            var result = await _service.UploadImagesFromStagingAsync(
                new ImageUploadRecordModel { StudentId = "student-1" }, ["uploads/staging/image.jpg"]);
            Assert.True(result.Success);
        }

        var expectedHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        Assert.Single(await _imageFingerprintRepository.GetByHashesAndStudentIdAsync([expectedHash], "student-1"));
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);
        
        var result = await _service.RemoveImageFromRecordAsync(
            uploadResult.Record!.Id, 
            "student-1", 
            0);
        
        Assert.True(result.Success);
        Assert.True(result.RecordDeleted);
        Assert.Equal(0, result.RemainingImageCount);
        
        var deletedRecord = await _service.GetUploadRecordAsync(uploadResult.Record.Id, "student-1");
        Assert.Null(deletedRecord);
    }

    [Fact]
    public async Task CreateReturnedRecordAsync_ShouldCreateReturnedRecord()
    {
        _mockOssService.Setup(x => x.DownloadAsync(It.IsAny<string>()))
            .ReturnsAsync(new MemoryStream(new byte[] { 1, 2, 3 }));

        var result = await _service.CreateReturnedRecordAsync(
            "student-1",
            new List<ImagePathEntry> { new() { Path = "uploads/old/path.jpg", Type = "mistake" } },
            "重新上传",
            "图片模糊，请重新拍摄");

        Assert.Equal(ReturnedRecordOperationOutcome.Created, result.Outcome);
        Assert.NotNull(result.Record);
        Assert.Equal((int)UploadStatus.Returned, result.Record.Status);
        Assert.Equal("图片模糊，请重新拍摄", result.Record.ReturnReason);

        // Verify persistence through repository round-trip.
        var persisted = await _service.GetUploadRecordAsync(result.Record!.Id, "student-1");
        Assert.NotNull(persisted);
        Assert.Equal("图片模糊，请重新拍摄", persisted!.ReturnReason);
    }

    [Fact]
    public async Task AppendImagesToRecordAsync_ShouldAppendImages()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);
        
        await _unitOfWork.SaveChangesAsync();
        
        _mockOssService.Setup(x => x.DownloadAsync(It.IsAny<string>()))
            .ReturnsAsync(new MemoryStream(new byte[] { 4, 5, 6 }));
        _mockOssService.Setup(x => x.CopyObjectAsync(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);
        
        var appendResult = await _service.AppendImagesToRecordAsync(
            uploadResult.Record!.Id, 
            "student-1", 
            new List<string> { "uploads/staging/new-part.jpg" });
        
        Assert.True(appendResult.Success);
        Assert.Equal(2, appendResult.Record!.ImagePaths.Count);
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");
        _mockOssService.Setup(x => x.DownloadAsync(It.IsAny<string>()))
            .ReturnsAsync(new MemoryStream(testImageData));
        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        var uploadResult = await _service.UploadImagesAsync(record, images);
        
        var result = await _service.RotateUploadImageAsync(
            uploadResult.Record!.Id, 
            "student-1", 
            0, 
            90);
        
        Assert.True(result);
        
        var updatedRecord = await _service.GetUploadRecordAsync(uploadResult.Record.Id, "student-1");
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);
        
        var result = await _service.RotateUploadImageAsync(
            uploadResult.Record!.Id, 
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);
        
        var result = await _service.RotateUploadImageAsync(
            uploadResult.Record!.Id, 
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);

        var result = await _service.RotateUploadImageAsync(
            uploadResult.Record!.Id,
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);

        var result = await _service.RotateUploadImageAsync(
            uploadResult.Record!.Id,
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);

        var result = await _service.RotateUploadImageAsync(
            uploadResult.Record!.Id,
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);

        var entity = await _dbContext.ImageUploadRecords.FindAsync(uploadResult.Record!.Id);
        Assert.NotNull(entity);
        entity.Status = (int)UploadStatus.Processing;
        await _unitOfWork.SaveChangesAsync();

        var result = await _service.RotateUploadImageAsync(
            uploadResult.Record.Id,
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        await _service.UploadImagesAsync(record, images);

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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);

        // Mark as Processing
        var entity = await _dbContext.ImageUploadRecords.FindAsync(uploadResult.Record!.Id);
        Assert.NotNull(entity);
        entity.Status = (int)UploadStatus.Processing;
        await _unitOfWork.SaveChangesAsync();

        var (items, totalCount) = await _service.GetProcessingUploadRecordsAsync(1, 10);

        Assert.Equal(1, totalCount);
        Assert.Single(items);
        Assert.Equal(uploadResult.Record.Id, items[0].Id);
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync((byte[] data, string fn, string ct, OssBucket b, string? f) =>
                $"uploads/student-1/2026/05/03/record/{fn}");

        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        var uploadResult = await _service.UploadImagesAsync(record, images);
        Assert.NotNull(uploadResult.Record);
        Assert.Equal(2, uploadResult.Record.ImagePaths.Count);

        // Remove only the first image
        var pathToRemove = uploadResult.Record.ImagePaths[0].Path;
        var result = await _service.RemoveProcessedImagesAsync(
            uploadResult.Record.Id,
            new List<string> { pathToRemove });

        Assert.True(result.Success);
        Assert.False(result.RecordDeleted);
        Assert.Equal(1, result.RemainingImageCount);

        // Verify the record still exists with 1 image
        var remaining = await _imageUploadRecordRepository.GetByIdAsync(uploadResult.Record.Id);
        Assert.NotNull(remaining);
        Assert.Single(remaining.ImagePaths);
        Assert.NotEqual(pathToRemove, remaining.ImagePaths[0].Path);

        // REQ-DELETE-05: fingerprints must be preserved (images were migrated, not deleted from OSS).
        // Both fingerprints (for the removed image and the remaining image) must still exist.
        Assert.Equal(2, _dbContext.ImageFingerprints.Count());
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

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        var uploadResult = await _service.UploadImagesAsync(record, images);
        Assert.NotNull(uploadResult.Record);

        var pathToRemove = uploadResult.Record.ImagePaths[0].Path;
        var result = await _service.RemoveProcessedImagesAsync(
            uploadResult.Record.Id,
            new List<string> { pathToRemove });

        Assert.True(result.Success);
        Assert.True(result.RecordDeleted);
        Assert.Equal(0, result.RemainingImageCount);

        // Verify the record is deleted
        var deleted = await _imageUploadRecordRepository.GetByIdAsync(uploadResult.Record.Id);
        Assert.Null(deleted);

        // REQ-DELETE-05: fingerprint must be preserved (image was migrated to mistakes/, not deleted from OSS).
        // The fingerprint's upload_record_id is set to NULL by the DB foreign key (ON DELETE SET NULL),
        // but the fingerprint row itself remains for future dedup.
        Assert.Single(_dbContext.ImageFingerprints);
        Assert.True(await _imageFingerprintRepository.ExistsByOssPathAsync(pathToRemove));
    }

    [Fact]
    public async Task RemoveProcessedImagesAsync_PreservesFingerprints_AllowsDedupAfterMigration()
    {
        // End-to-end scenario for REQ-DELETE-05:
        // 1. Upload an image → fingerprint written with oss_path = uploads/...
        // 2. Simulate UploadPollingWorker migrating the image uploads/ → mistakes/
        //    (the worker calls RemoveProcessedImagesAsync AFTER CopyObject+Delete on OSS).
        // 3. Upload the SAME image bytes again → dedup must still hit (via lazy validation
        //    finding the object under the mistakes/ prefix) and return Success=false.

        var record = new ImageUploadRecordModel { StudentId = "student-1" };
        var imageBytes = new byte[] { 7, 8, 9, 10, 11 };

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");
        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);

        // Step 1: initial upload
        var uploadResult = await _service.UploadImagesAsync(record, new List<byte[]> { imageBytes });
        Assert.True(uploadResult.Success);
        var originalPath = uploadResult.Record!.ImagePaths[0].Path; // uploads/student-1/...
        Assert.StartsWith("uploads/", originalPath);

        // Step 2: simulate migration — original uploads/ object gone, mistakes/ object present
        var migratedPath = "mistakes/student-1/2026/05/03/record/upload_0.jpg";
        _mockOssService.Setup(x => x.ObjectExistsAsync(originalPath)).ReturnsAsync(false);
        _mockOssService.Setup(x => x.ObjectExistsAsync(migratedPath)).ReturnsAsync(true);

        // Worker calls RemoveProcessedImagesAsync after migrating the OSS object.
        var removeResult = await _service.RemoveProcessedImagesAsync(
            uploadResult.Record.Id,
            new List<string> { originalPath });
        Assert.True(removeResult.Success);
        Assert.True(removeResult.RecordDeleted);

        // Fingerprint must still be present, pointing at the old uploads/ path (lazy validation
        // will correct it on the next dedup hit).
        Assert.Single(_dbContext.ImageFingerprints);
        Assert.True(await _imageFingerprintRepository.ExistsByOssPathAsync(originalPath));

        // Step 3: re-upload the same bytes — dedup must hit via lazy validation
        var secondRecord = new ImageUploadRecordModel { StudentId = "student-1" };
        var secondResult = await _service.UploadImagesAsync(secondRecord, new List<byte[]> { imageBytes });

        Assert.False(secondResult.Success);
        Assert.NotEmpty(secondResult.Duplicates);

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

    [Fact]
    public async Task UploadImagesFromStagingAsync_WithClientHashes_ShouldNotDownloadFromOss()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };

        _mockOssService.Setup(x => x.CopyObjectAsync(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);

        // Provide a client hash that does not collide with any existing fingerprint for this student.
        // ResolveImageHashes must adopt it directly and skip OSS DownloadAsync entirely.
        var clientHashes = new List<string> { "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" };

        var result = await _service.UploadImagesFromStagingAsync(
            record,
            new List<string> { "uploads/staging/part1/upload.jpg" },
            clientHashes);

        Assert.True(result.Success);
        Assert.NotNull(result.Record);
        _mockOssService.Verify(x => x.DownloadAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task UploadImagesFromStagingAsync_WithoutClientHashes_ShouldFallbackToDownload()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };

        _mockOssService.Setup(x => x.DownloadAsync(It.IsAny<string>()))
            .ReturnsAsync(new MemoryStream(new byte[] { 1, 2, 3 }));
        _mockOssService.Setup(x => x.CopyObjectAsync(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);

        var result = await _service.UploadImagesFromStagingAsync(
            record,
            new List<string> { "uploads/staging/part1/upload.jpg" });

        Assert.True(result.Success);
        Assert.NotNull(result.Record);
        _mockOssService.Verify(x => x.DownloadAsync(It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task AppendImagesToRecordAsync_WithClientHashes_ShouldNotDownloadFromOss()
    {
        var record = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var images = new List<byte[]> { new byte[] { 1, 2, 3 } };

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");

        var uploadResult = await _service.UploadImagesAsync(record, images);
        await _unitOfWork.SaveChangesAsync();

        _mockOssService.Setup(x => x.CopyObjectAsync(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);

        // Provide a client hash that does not collide with the seeded image's hash.
        var clientHashes = new List<string> { "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb" };

        var appendResult = await _service.AppendImagesToRecordAsync(
            uploadResult.Record!.Id,
            "student-1",
            new List<string> { "uploads/staging/new-part.jpg" },
            clientHashes);

        Assert.True(appendResult.Success);
        Assert.Equal(2, appendResult.Record!.ImagePaths.Count);
        _mockOssService.Verify(x => x.DownloadAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task UploadImagesFromStagingAsync_WithClientHashes_DuplicateDetected()
    {
        // Seed an existing fingerprint by uploading normally.
        var seedRecord = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };
        var seedImage = new byte[] { 1, 2, 3 };
        var seedImages = new List<byte[]> { seedImage };

        _mockOssService.Setup(x => x.UploadAsync(
                It.IsAny<byte[]>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploads/student-1/2026/05/03/record/upload_0.jpg");
        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);

        await _service.UploadImagesAsync(seedRecord, seedImages);

        // The client hash matches the seeded image's real SHA-256, so dedup must trigger
        // without downloading the staging object.
        var realHash = ComputeSha256Hash(seedImage);
        var clientHashes = new List<string> { realHash };

        var newRecord = new ImageUploadRecordModel
        {
            StudentId = "student-1"
        };

        var result = await _service.UploadImagesFromStagingAsync(
            newRecord,
            new List<string> { "uploads/staging/dup-part.jpg" },
            clientHashes);

        Assert.False(result.Success);
        Assert.NotEmpty(result.Duplicates);
        _mockOssService.Verify(x => x.DownloadAsync(It.IsAny<string>()), Times.Never);
    }

    // ============================================================
    // Lazy Validation & Reconciliation Tests (REQ-LAZY-01 ~ REQ-RECON-03)
    // ============================================================

    [Fact]
    public async Task Dedup_WithLazyValidation_OssPathExists_ShouldReturnDuplicate()
    {
        // Seed a fingerprint that points to an existing OSS object.
        var hash = new string('a', 64);
        var ossPath = "uploads/student-1/img.jpg";
        await _imageFingerprintRepository.AddRangeAsync(new List<ImageFingerprintModel>
        {
            new()
            {
                Hash = hash,
                StudentId = "student-1",
                UploadRecordId = Guid.NewGuid(),
                ImageIndex = 0,
                OssPath = ossPath,
                CreatedAt = DateTimeOffset.UtcNow
            }
        });
        await _unitOfWork.SaveChangesAsync();

        // OSS HEAD-check confirms the object exists → fingerprint is valid → real duplicate.
        _mockOssService.Setup(x => x.ObjectExistsAsync(ossPath)).ReturnsAsync(true);
        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);

        var record = new ImageUploadRecordModel { StudentId = "student-1" };
        var result = await _service.UploadImagesFromStagingAsync(
            record,
            new List<string> { "uploads/staging/test/upload.jpg" },
            new List<string> { hash });

        Assert.False(result.Success);
        Assert.NotEmpty(result.Duplicates);
    }

    [Fact]
    public async Task Dedup_WithLazyValidation_OssPathNotExists_ButMistakesPrefixExists_ShouldUpdatePathAndReturnDuplicate()
    {
        var hash = new string('a', 64);
        var oldPath = "uploads/student-1/img.jpg";
        var newPath = "mistakes/student-1/img.jpg";
        await _imageFingerprintRepository.AddRangeAsync(new List<ImageFingerprintModel>
        {
            new()
            {
                Hash = hash,
                StudentId = "student-1",
                UploadRecordId = Guid.NewGuid(),
                ImageIndex = 0,
                OssPath = oldPath,
                CreatedAt = DateTimeOffset.UtcNow
            }
        });
        await _unitOfWork.SaveChangesAsync();

        // Original path missing, but mistakes/ prefix exists → path updated, still a real duplicate.
        _mockOssService.Setup(x => x.ObjectExistsAsync(oldPath)).ReturnsAsync(false);
        _mockOssService.Setup(x => x.ObjectExistsAsync(newPath)).ReturnsAsync(true);
        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);

        var record = new ImageUploadRecordModel { StudentId = "student-1" };
        var result = await _service.UploadImagesFromStagingAsync(
            record,
            new List<string> { "uploads/staging/test/upload.jpg" },
            new List<string> { hash });

        Assert.False(result.Success);
        Assert.NotEmpty(result.Duplicates);
    }

    [Fact]
    public async Task Dedup_WithLazyValidation_OssPathNotExists_AnyPrefixNotExists_ShouldDeleteFingerprintAndNotReturnDuplicate()
    {
        var hash = new string('a', 64);
        var ossPath = "uploads/student-1/img.jpg";
        await _imageFingerprintRepository.AddRangeAsync(new List<ImageFingerprintModel>
        {
            new()
            {
                Hash = hash,
                StudentId = "student-1",
                UploadRecordId = Guid.NewGuid(),
                ImageIndex = 0,
                OssPath = ossPath,
                CreatedAt = DateTimeOffset.UtcNow
            }
        });
        await _unitOfWork.SaveChangesAsync();

        // All paths missing → fingerprint is a zombie → deleted → no real duplicate → upload proceeds.
        _mockOssService.Setup(x => x.ObjectExistsAsync(It.IsAny<string>())).ReturnsAsync(false);
        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);
        _mockOssService.Setup(x => x.CopyObjectAsync(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);

        var record = new ImageUploadRecordModel { StudentId = "student-1" };
        var result = await _service.UploadImagesFromStagingAsync(
            record,
            new List<string> { "uploads/staging/test/upload.jpg" },
            new List<string> { hash });

        // Zombie deleted → no real duplicate → upload succeeds.
        Assert.True(result.Success);

        // The zombie fingerprint (old oss_path) should be deleted from DB.
        Assert.False(await _imageFingerprintRepository.ExistsByOssPathAsync(ossPath));
    }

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
