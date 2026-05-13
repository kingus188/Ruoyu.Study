using System;
using System.Collections.Generic;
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
            _unitOfWork,
            _mockOssService.Object,
            _uploadAnalysisQueue,
            _mockImageUploadLogger.Object);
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

        var hash1 = ComputeSha256(image1);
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

        var (items, totalCount) = await _service.GetUploadRecordsAsync("student-1", 0, -1, 1, 3);

        Assert.Equal(5, totalCount);
        Assert.Equal(3, items.Count);
    }

    private static string ComputeSha256(byte[] data)
    {
        var hashBytes = System.Security.Cryptography.SHA256.HashData(data);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }
}
