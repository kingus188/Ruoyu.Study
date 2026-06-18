using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Grpc.Core;
using Moq;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Contract.Protos;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;
using DomainUploadStatus = Ruoyu.Study.Student.Domain.Services.UploadStatus;
using ProtoUploadStatus = Ruoyu.Study.Student.Contract.Protos.UploadStatus;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// 补充测试：覆盖 GetPresignedUrl、StageImage、MigrateImagesToMistake、
/// MarkUploadRecordAsReturned、RemoveImagesFromRecord 的边界场景。
/// </summary>
public class StudentLearningServiceImplAdditionalTests : IDisposable
{
    private readonly TestDbContextHelper _dbHelper;
    private readonly ImageUploadRecordRepository _uploadRecordRepo;
    private readonly ImageFingerprintRepository _fingerprintRepo;
    private readonly UnitOfWork _unitOfWork;
    private readonly Mock<IOssService> _ossServiceMock;

    public StudentLearningServiceImplAdditionalTests()
    {
        _dbHelper = new TestDbContextHelper();
        _uploadRecordRepo = new ImageUploadRecordRepository(_dbHelper.Context);
        _fingerprintRepo = new ImageFingerprintRepository(_dbHelper.Context);
        _unitOfWork = new UnitOfWork(_dbHelper.Context);
        _ossServiceMock = new Mock<IOssService>();
    }

    public void Dispose() => _dbHelper.Dispose();

    private ServerCallContext CreateContext()
    {
        return TestServerCallContextImpl.Create(
            requestHeaders: new Metadata(),
            cancellationToken: CancellationToken.None);
    }

    private StudentLearningServiceImpl CreateService()
    {
        var mockAnalyzer = new Mock<IUploadAnalyzer>();
        mockAnalyzer.Setup(x => x.AnalyzeAsync(It.IsAny<string>(), It.IsAny<List<string>>()))
            .ReturnsAsync(new AnalysisResult { Groups = new List<ImageGroup>(), Skipped = true });

        var mockProfileService = new Mock<StudentProfileDomainService>(null!, null!, null!);
        var mockMappingService = new Mock<StudentUserMappingDomainService>(null!, null!, null!);
        var mockOpenSubjectService = new Mock<StudentOpenSubjectDomainService>(null!);

        return new StudentLearningServiceImpl(
            new ImageUploadDomainService(
                _uploadRecordRepo,
                _fingerprintRepo,
                _unitOfWork,
                _ossServiceMock.Object,
                Mock.Of<IUploadAnalysisQueue>(),
                Microsoft.Extensions.Options.Options.Create(new VlAnalyzerOptions()),
                Mock.Of<Microsoft.Extensions.Logging.ILogger<ImageUploadDomainService>>()),
            mockProfileService.Object,
            mockMappingService.Object,
            mockOpenSubjectService.Object,
            _uploadRecordRepo,
            _unitOfWork,
            _ossServiceMock.Object,
            mockAnalyzer.Object,
            Mock.Of<Microsoft.Extensions.Logging.ILogger<StudentLearningServiceImpl>>());
    }

    private async Task<ImageUploadRecordModel> SeedRecordAsync(
        string studentId, List<string> paths, int status = (int)DomainUploadStatus.Pending)
    {
        var record = new ImageUploadRecordModel
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            Status = status,
            ImagePaths = paths,
            ImageRotations = new List<int>(new int[paths.Count]),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        await _uploadRecordRepo.AddAsync(record);
        await _unitOfWork.SaveChangesAsync();
        return record;
    }

    private static Stream CreateTestImageStream(int width = 100, int height = 100)
    {
        using var image = new Image<Rgb24>(width, height);
        var stream = new MemoryStream();
        image.SaveAsJpeg(stream);
        stream.Position = 0;
        return stream;
    }

    // ============================================================
    // GetPresignedUrl 补充测试
    // ============================================================

    #region GetPresignedUrl Additional Tests

    [Fact]
    public async Task GetPresignedUrl_EmptyObjectPath_ShouldThrowInvalidArgument()
    {
        var service = CreateService();

        var request = new GetPresignedUrlRequest
        {
            ObjectPath = "",
            Size = "full"
        };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.GetPresignedUrl(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("object_path", ex.Status.Detail.ToLower());
    }

    [Fact]
    public async Task GetPresignedUrl_ObjectNotFoundInOss_ShouldThrowNotFound()
    {
        var service = CreateService();
        var objectPath = "uploads/nonexistent/image.jpg";

        _ossServiceMock.Setup(x => x.ObjectExistsAsync(objectPath)).ReturnsAsync(false);

        var request = new GetPresignedUrlRequest
        {
            ObjectPath = objectPath,
            Size = "full"
        };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.GetPresignedUrl(request, CreateContext()));

        Assert.Equal(StatusCode.NotFound, ex.StatusCode);
        Assert.Contains(objectPath, ex.Status.Detail);
    }

    [Fact]
    public async Task GetPresignedUrl_CustomExpirySeconds_ShouldUseCustomExpiry()
    {
        var service = CreateService();
        var objectPath = "uploads/test/image.jpg";

        _ossServiceMock.Setup(x => x.ObjectExistsAsync(objectPath)).ReturnsAsync(true);
        _ossServiceMock.Setup(x => x.GetPresignedUrlAsync(objectPath, 7200)).ReturnsAsync("http://custom-expiry-url");

        var request = new GetPresignedUrlRequest
        {
            ObjectPath = objectPath,
            ExpirySeconds = 7200,
            Size = "full"
        };

        var response = await service.GetPresignedUrl(request, CreateContext());

        Assert.Equal("http://custom-expiry-url", response.Url);
        Assert.Equal(7200, response.ExpirySeconds);
        _ossServiceMock.Verify(x => x.GetPresignedUrlAsync(objectPath, 7200), Times.Once);
    }

    [Fact]
    public async Task GetPresignedUrl_ZeroExpirySeconds_ShouldDefaultTo3600()
    {
        var service = CreateService();
        var objectPath = "uploads/test/image.jpg";

        _ossServiceMock.Setup(x => x.ObjectExistsAsync(objectPath)).ReturnsAsync(true);
        _ossServiceMock.Setup(x => x.GetPresignedUrlAsync(objectPath, 3600)).ReturnsAsync("http://default-expiry-url");

        var request = new GetPresignedUrlRequest
        {
            ObjectPath = objectPath,
            ExpirySeconds = 0,
            Size = "full"
        };

        var response = await service.GetPresignedUrl(request, CreateContext());

        Assert.Equal("http://default-expiry-url", response.Url);
        Assert.Equal(3600, response.ExpirySeconds);
    }

    [Fact]
    public async Task GetPresignedUrl_CaseInsensitiveSize_ShouldReturnThumbnailUrl()
    {
        var service = CreateService();
        var objectPath = "uploads/test/image.jpg";
        var thumbnailPath = "uploads/test/image_small.jpg";

        _ossServiceMock.Setup(x => x.ObjectExistsAsync(objectPath)).ReturnsAsync(true);
        _ossServiceMock.Setup(x => x.ObjectExistsAsync(thumbnailPath)).ReturnsAsync(true);
        _ossServiceMock.Setup(x => x.GetPresignedUrlAsync(thumbnailPath, 3600)).ReturnsAsync("http://thumbnail-url");

        var request = new GetPresignedUrlRequest
        {
            ObjectPath = objectPath,
            Size = "SMALL"
        };

        var response = await service.GetPresignedUrl(request, CreateContext());

        Assert.Equal("http://thumbnail-url", response.Url);
    }

    [Fact]
    public async Task GetPresignedUrl_MediumSizeThumbnailCached_ShouldReturnCachedUrl()
    {
        var service = CreateService();
        var objectPath = "uploads/test/image.jpg";
        var thumbnailPath = "uploads/test/image_medium.jpg";

        _ossServiceMock.Setup(x => x.ObjectExistsAsync(objectPath)).ReturnsAsync(true);
        _ossServiceMock.Setup(x => x.ObjectExistsAsync(thumbnailPath)).ReturnsAsync(true);
        _ossServiceMock.Setup(x => x.GetPresignedUrlAsync(thumbnailPath, 3600)).ReturnsAsync("http://medium-url");

        var request = new GetPresignedUrlRequest
        {
            ObjectPath = objectPath,
            Size = "medium"
        };

        var response = await service.GetPresignedUrl(request, CreateContext());

        Assert.Equal("http://medium-url", response.Url);
        _ossServiceMock.Verify(x => x.DownloadAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GetPresignedUrl_ThumbnailSizeNotCached_GeneratesAndReturnsUrl()
    {
        var service = CreateService();
        var objectPath = "uploads/test/image.jpg";
        var thumbnailPath = "uploads/test/image_thumbnail.jpg";

        _ossServiceMock.Setup(x => x.ObjectExistsAsync(objectPath)).ReturnsAsync(true);
        _ossServiceMock.Setup(x => x.ObjectExistsAsync(thumbnailPath)).ReturnsAsync(false);
        _ossServiceMock.Setup(x => x.DownloadAsync(objectPath)).ReturnsAsync(CreateTestImageStream());
        _ossServiceMock.Setup(x => x.UploadAsync(
                It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>(),
                OssBucket.Uploads, It.IsAny<string>()))
            .ReturnsAsync(thumbnailPath);
        _ossServiceMock.Setup(x => x.GetPresignedUrlAsync(thumbnailPath, 3600))
            .ReturnsAsync("http://thumbnail-generated-url");

        var request = new GetPresignedUrlRequest
        {
            ObjectPath = objectPath,
            Size = "thumbnail"
        };

        var response = await service.GetPresignedUrl(request, CreateContext());

        Assert.Equal("http://thumbnail-generated-url", response.Url);
        _ossServiceMock.Verify(x => x.UploadAsync(
            It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>(),
            OssBucket.Uploads, It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task GetPresignedUrl_OssInternalError_ShouldThrowInternal()
    {
        var service = CreateService();
        var objectPath = "uploads/test/image.jpg";

        _ossServiceMock.Setup(x => x.ObjectExistsAsync(objectPath)).ReturnsAsync(true);
        _ossServiceMock.Setup(x => x.GetPresignedUrlAsync(objectPath, 3600))
            .ThrowsAsync(new Exception("OSS internal error"));

        var request = new GetPresignedUrlRequest
        {
            ObjectPath = objectPath,
            Size = "full"
        };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.GetPresignedUrl(request, CreateContext()));

        Assert.Equal(StatusCode.Internal, ex.StatusCode);
        Assert.Contains("Failed to generate presigned URL", ex.Status.Detail);
    }

    #endregion

    // ============================================================
    // StageImage 补充测试
    // ============================================================

    #region StageImage Additional Tests

    [Fact]
    public async Task StageImage_DefaultContentType_ShouldUseImageJpeg()
    {
        var service = CreateService();
        var stagingPath = "uploads/staging/abc123/upload.jpg";

        _ossServiceMock.Setup(x => x.UploadAsync(
                It.IsAny<Stream>(),
                "upload.jpg",
                "image/jpeg",
                OssBucket.Uploads,
                It.Is<string>(f => f.StartsWith("staging/"))))
            .ReturnsAsync(stagingPath);

        var request = new StageImageRequest
        {
            ImageData = Google.Protobuf.ByteString.CopyFrom(new byte[] { 0xFF, 0xD8, 0xFF })
            // ContentType 未设置，应默认为 "image/jpeg"
        };

        var response = await service.StageImage(request, CreateContext());

        Assert.True(response.Success);
        Assert.Equal(stagingPath, response.StagingPath);
        _ossServiceMock.Verify(x => x.UploadAsync(
            It.IsAny<Stream>(),
            "upload.jpg",
            "image/jpeg",
            OssBucket.Uploads,
            It.Is<string>(f => f.StartsWith("staging/"))), Times.Once);
    }

    [Fact]
    public async Task StageImage_CustomContentType_ShouldPassThrough()
    {
        var service = CreateService();
        var stagingPath = "uploads/staging/abc123/upload.jpg";

        _ossServiceMock.Setup(x => x.UploadAsync(
                It.IsAny<Stream>(),
                "upload.jpg",
                "image/png",
                OssBucket.Uploads,
                It.Is<string>(f => f.StartsWith("staging/"))))
            .ReturnsAsync(stagingPath);

        var request = new StageImageRequest
        {
            ImageData = Google.Protobuf.ByteString.CopyFrom(new byte[] { 0x89, 0x50, 0x4E, 0x47 }),
            ContentType = "image/png"
        };

        var response = await service.StageImage(request, CreateContext());

        Assert.True(response.Success);
        Assert.Equal(stagingPath, response.StagingPath);
        _ossServiceMock.Verify(x => x.UploadAsync(
            It.IsAny<Stream>(),
            "upload.jpg",
            "image/png",
            OssBucket.Uploads,
            It.Is<string>(f => f.StartsWith("staging/"))), Times.Once);
    }

    [Fact]
    public async Task StageImage_StagingPathContainsGuidPartId()
    {
        var service = CreateService();

        _ossServiceMock.Setup(x => x.UploadAsync(
                It.IsAny<Stream>(),
                "upload.jpg",
                "image/jpeg",
                OssBucket.Uploads,
                It.IsAny<string>()))
            .ReturnsAsync("uploads/staging/someguid/upload.jpg");

        var request = new StageImageRequest
        {
            ImageData = Google.Protobuf.ByteString.CopyFrom(new byte[] { 0xFF, 0xD8, 0xFF }),
            ContentType = "image/jpeg"
        };

        var response = await service.StageImage(request, CreateContext());

        Assert.True(response.Success);
        // 验证 staging folder 格式为 staging/{guid}（guid 为 32 位 N 格式）
        _ossServiceMock.Verify(x => x.UploadAsync(
            It.IsAny<Stream>(),
            "upload.jpg",
            "image/jpeg",
            OssBucket.Uploads,
            It.Is<string>(f => f.StartsWith("staging/") && f.Length >= "staging/".Length + 32)),
            Times.Once);
    }

    #endregion

    // ============================================================
    // MigrateImagesToMistake 补充测试
    // ============================================================

    #region MigrateImagesToMistake Additional Tests

    [Fact]
    public async Task MigrateImagesToMistake_EmptySourcePaths_ShouldThrowInvalidArgument()
    {
        var service = CreateService();

        var request = new MigrateImagesToMistakeRequest();
        // SourcePaths 为空

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.MigrateImagesToMistake(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("source path", ex.Status.Detail.ToLower());
    }

    [Fact]
    public async Task MigrateImagesToMistake_MixedValidAndInvalidPaths_ShouldReturnPartialResults()
    {
        var service = CreateService();

        _ossServiceMock.Setup(x => x.CopyObjectAsync("uploads/2025/valid.jpg", "mistakes/2025/valid.jpg"))
            .Returns(Task.CompletedTask);
        _ossServiceMock.Setup(x => x.DeleteAsync("uploads/2025/valid.jpg"))
            .ReturnsAsync(true);

        var request = new MigrateImagesToMistakeRequest();
        request.SourcePaths.Add("uploads/2025/valid.jpg");
        request.SourcePaths.Add("other/invalid.jpg"); // 不以 uploads/ 开头

        var response = await service.MigrateImagesToMistake(request, CreateContext());

        Assert.Equal(2, response.Results.Count);
        Assert.True(response.Results[0].Success);
        Assert.Equal("mistakes/2025/valid.jpg", response.Results[0].NewPath);
        Assert.False(response.Results[1].Success);
        Assert.Contains("uploads/", response.Results[1].ErrorMessage);
    }

    [Fact]
    public async Task MigrateImagesToMistake_CaseInsensitivePrefix_ShouldSucceed()
    {
        var service = CreateService();

        _ossServiceMock.Setup(x => x.CopyObjectAsync("Uploads/2025/img.jpg", "mistakes/2025/img.jpg"))
            .Returns(Task.CompletedTask);
        _ossServiceMock.Setup(x => x.DeleteAsync("Uploads/2025/img.jpg"))
            .ReturnsAsync(true);

        var request = new MigrateImagesToMistakeRequest();
        request.SourcePaths.Add("Uploads/2025/img.jpg");

        var response = await service.MigrateImagesToMistake(request, CreateContext());

        Assert.Single(response.Results);
        Assert.True(response.Results[0].Success);
        Assert.Equal("mistakes/2025/img.jpg", response.Results[0].NewPath);
    }

    [Fact]
    public async Task MigrateImagesToMistake_DeleteSourceFailsAfterCopy_ShouldStillSucceed()
    {
        var service = CreateService();

        _ossServiceMock.Setup(x => x.CopyObjectAsync("uploads/2025/img.jpg", "mistakes/2025/img.jpg"))
            .Returns(Task.CompletedTask);
        _ossServiceMock.Setup(x => x.DeleteAsync("uploads/2025/img.jpg"))
            .ThrowsAsync(new Exception("Delete failed"));

        var request = new MigrateImagesToMistakeRequest();
        request.SourcePaths.Add("uploads/2025/img.jpg");

        var response = await service.MigrateImagesToMistake(request, CreateContext());

        Assert.Single(response.Results);
        Assert.True(response.Results[0].Success);
        Assert.Equal("mistakes/2025/img.jpg", response.Results[0].NewPath);
    }

    [Fact]
    public async Task MigrateImagesToMistake_NewPathReplacesUploadsWithMistakes()
    {
        var service = CreateService();

        _ossServiceMock.Setup(x => x.CopyObjectAsync("uploads/2025/06/deep/img.jpg", "mistakes/2025/06/deep/img.jpg"))
            .Returns(Task.CompletedTask);
        _ossServiceMock.Setup(x => x.DeleteAsync("uploads/2025/06/deep/img.jpg"))
            .ReturnsAsync(true);

        var request = new MigrateImagesToMistakeRequest();
        request.SourcePaths.Add("uploads/2025/06/deep/img.jpg");

        var response = await service.MigrateImagesToMistake(request, CreateContext());

        Assert.Single(response.Results);
        Assert.True(response.Results[0].Success);
        Assert.Equal("mistakes/2025/06/deep/img.jpg", response.Results[0].NewPath);
    }

    #endregion

    // ============================================================
    // MarkUploadRecordAsReturned 补充测试
    // ============================================================

    #region MarkUploadRecordAsReturned Additional Tests

    [Fact]
    public async Task MarkUploadRecordAsReturned_InvalidRecordId_ShouldThrowInvalidArgument()
    {
        var service = CreateService();

        var request = new MarkUploadRecordAsReturnedRequest
        {
            RecordId = "not-a-guid",
            StudentId = "student-1",
            Comments = "Test"
        };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.MarkUploadRecordAsReturned(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task MarkUploadRecordAsReturned_EmptyStudentId_ShouldThrowInvalidArgument()
    {
        var service = CreateService();

        var request = new MarkUploadRecordAsReturnedRequest
        {
            RecordId = Guid.NewGuid().ToString(),
            StudentId = "",
            Comments = "Test"
        };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.MarkUploadRecordAsReturned(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task MarkUploadRecordAsReturned_RecordNotFound_ShouldReturnFalse()
    {
        var service = CreateService();

        var request = new MarkUploadRecordAsReturnedRequest
        {
            RecordId = Guid.NewGuid().ToString(),
            StudentId = "student-nonexistent",
            Comments = "Return"
        };

        var response = await service.MarkUploadRecordAsReturned(request, CreateContext());

        Assert.False(response.Success);
        Assert.NotEmpty(response.ErrorMessage);
    }

    [Fact]
    public async Task MarkUploadRecordAsReturned_WithComments_ShouldSucceed()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test.jpg" });

        var request = new MarkUploadRecordAsReturnedRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-1",
            Comments = "Returned due to blurry images"
        };

        var response = await service.MarkUploadRecordAsReturned(request, CreateContext());

        Assert.True(response.Success);
        Assert.Empty(response.ErrorMessage);
    }

    [Fact]
    public async Task MarkUploadRecordAsReturned_AlreadyReturnedRecord_ShouldBeIdempotent()
    {
        var service = CreateService();
        var record = await SeedRecordAsync(
            "student-1",
            new List<string> { "uploads/s1/test.jpg" },
            (int)DomainUploadStatus.Returned);

        var request = new MarkUploadRecordAsReturnedRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-1",
            Comments = "Return again"
        };

        var response = await service.MarkUploadRecordAsReturned(request, CreateContext());

        // 领域服务对已退回记录再次标记退回是幂等的，返回 true
        Assert.True(response.Success);
    }

    #endregion

    // ============================================================
    // RemoveImagesFromRecord 补充测试
    // ============================================================

    #region RemoveImagesFromRecord Additional Tests

    [Fact]
    public async Task RemoveImagesFromRecord_InvalidRecordId_ShouldThrowInvalidArgument()
    {
        var service = CreateService();

        var request = new RemoveImagesFromRecordRequest
        {
            RecordId = "not-a-guid",
            StudentId = "student-1"
        };
        request.ImagePaths.Add("uploads/s1/test.jpg");

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.RemoveImagesFromRecord(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task RemoveImagesFromRecord_EmptyStudentId_ShouldThrowInvalidArgument()
    {
        var service = CreateService();

        var request = new RemoveImagesFromRecordRequest
        {
            RecordId = Guid.NewGuid().ToString(),
            StudentId = ""
        };
        request.ImagePaths.Add("uploads/s1/test.jpg");

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.RemoveImagesFromRecord(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task RemoveImagesFromRecord_RemoveAllImages_ShouldDeleteRecord()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test.jpg" });

        var request = new RemoveImagesFromRecordRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-1"
        };
        request.ImagePaths.Add("uploads/s1/test.jpg");

        var response = await service.RemoveImagesFromRecord(request, CreateContext());

        Assert.True(response.Success);
        Assert.True(response.RecordDeleted);
        Assert.Equal(0, response.RemainingImageCount);
    }

    [Fact]
    public async Task RemoveImagesFromRecord_RemovePartialImages_ShouldKeepRemaining()
    {
        var service = CreateService();
        var record = await SeedRecordAsync(
            "student-1",
            new List<string> { "uploads/s1/test1.jpg", "uploads/s1/test2.jpg", "uploads/s1/test3.jpg" });

        var request = new RemoveImagesFromRecordRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-1"
        };
        request.ImagePaths.Add("uploads/s1/test1.jpg");
        request.ImagePaths.Add("uploads/s1/test3.jpg");

        var response = await service.RemoveImagesFromRecord(request, CreateContext());

        Assert.True(response.Success);
        Assert.False(response.RecordDeleted);
        Assert.Equal(1, response.RemainingImageCount);
    }

    [Fact]
    public async Task RemoveImagesFromRecord_RecordNotFound_ShouldReturnFalse()
    {
        var service = CreateService();

        var request = new RemoveImagesFromRecordRequest
        {
            RecordId = Guid.NewGuid().ToString(),
            StudentId = "student-nonexistent"
        };
        request.ImagePaths.Add("uploads/s1/test.jpg");

        var response = await service.RemoveImagesFromRecord(request, CreateContext());

        Assert.False(response.Success);
    }

    [Fact]
    public async Task RemoveImagesFromRecord_StudentIdMismatch_ShouldReturnFalse()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test1.jpg", "uploads/s1/test2.jpg" });

        var request = new RemoveImagesFromRecordRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-2"
        };
        request.ImagePaths.Add("uploads/s1/test1.jpg");

        var response = await service.RemoveImagesFromRecord(request, CreateContext());

        Assert.False(response.Success);
    }

    #endregion
}
