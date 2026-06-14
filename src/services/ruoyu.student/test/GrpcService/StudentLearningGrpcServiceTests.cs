using System;
using System.Collections.Generic;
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
using System.IO;

namespace Ruoyu.Study.Student.Domain.Tests;

public class StudentLearningGrpcServiceTests : IDisposable
{
    private readonly TestDbContextHelper _dbHelper;
    private readonly ImageUploadRecordRepository _uploadRecordRepo;
    private readonly ImageFingerprintRepository _fingerprintRepo;
    private readonly UnitOfWork _unitOfWork;
    private readonly Mock<IOssService> _ossServiceMock;

    public StudentLearningGrpcServiceTests()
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

        var mockDispatcher = new Mock<IUploadDispatcher>();
        mockDispatcher.Setup(x => x.IsHomeworkServiceAvailableAsync()).ReturnsAsync(true);
        mockDispatcher.Setup(x => x.IsMistakeServiceAvailableAsync()).ReturnsAsync(true);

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
            Mock.Of<Microsoft.Extensions.Logging.ILogger<StudentLearningServiceImpl>>());
    }

    private async Task<ImageUploadRecordModel> SeedRecordAsync(string studentId, List<string> paths, int status = 1)
    {
        var record = new ImageUploadRecordModel
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            Status = status,
            ImagePaths = paths,
            ImageRotations = new List<int>(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        await _uploadRecordRepo.AddAsync(record);
        await _unitOfWork.SaveChangesAsync();
        return record;
    }

    #region UploadImages Tests

    [Fact]
    public async Task UploadImages_WhenStudentIdIsEmpty_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new UploadImagesRequest
        {
            StudentId = "",
            Comments = "Test"
        };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.UploadImages(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task UploadImages_WhenNoImages_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new UploadImagesRequest
        {
            StudentId = "student-1",
            Comments = "Test"
            // No images
        };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.UploadImages(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("image", ex.Status.Detail.ToLower());
    }

    #endregion

    #region GetUploadRecord Tests

    [Fact]
    public async Task GetUploadRecord_WhenRecordExists_ShouldReturnRecord()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test.jpg" });

        var request = new GetUploadRecordRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-1"
        };

        var response = await service.GetUploadRecord(request, CreateContext());

        Assert.Equal(record.Id.ToString(), response.Id);
        Assert.Equal("student-1", response.StudentId);
    }

    [Fact]
    public async Task GetUploadRecord_WhenRecordNotFound_ShouldThrowNotFound()
    {
        var service = CreateService();
        var request = new GetUploadRecordRequest
        {
            RecordId = Guid.NewGuid().ToString(),
            StudentId = "student-1"
        };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.GetUploadRecord(request, CreateContext()));

        Assert.Equal(StatusCode.NotFound, ex.StatusCode);
    }

    #endregion

    #region DeleteUploadRecord Tests

    [Fact]
    public async Task DeleteUploadRecord_WhenRecordExistsAndPending_ShouldDelete()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test.jpg" });

        var request = new DeleteUploadRecordRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-1"
        };

        var response = await service.DeleteUploadRecord(request, CreateContext());

        Assert.True(response.Success);
    }

    [Fact]
    public async Task DeleteUploadRecord_WhenProcessing_ShouldFail()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test.jpg" }, (int)DomainUploadStatus.Processing);

        var request = new DeleteUploadRecordRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-1"
        };

        var response = await service.DeleteUploadRecord(request, CreateContext());

        Assert.False(response.Success);
    }

    #endregion

    #region ResetUploadRecordStatus Tests

    [Fact]
    public async Task ResetUploadRecordStatus_WhenRecordExists_ShouldResetStatus()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test.jpg" }, (int)DomainUploadStatus.Failed);

        var request = new ResetUploadRecordStatusRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-1",
            TargetStatus = ProtoUploadStatus.Pending
        };

        var response = await service.ResetUploadRecordStatus(request, CreateContext());

        Assert.True(response.Success);
    }

    #endregion

    #region MarkUploadRecordUnderReview Tests

    [Fact]
    public async Task MarkUploadRecordUnderReview_WhenRecordExists_ShouldMarkUnderReview()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test.jpg" });

        var request = new MarkUploadRecordUnderReviewRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-1"
        };

        var response = await service.MarkUploadRecordUnderReview(request, CreateContext());

        Assert.True(response.Success);
    }

    #endregion

    #region CheckImagesExist Tests

    [Fact]
    public async Task CheckImagesExist_WhenHashesExist_ShouldReturnExistenceInfo()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test.jpg" });

        // Add fingerprint using AddRangeAsync
        var fingerprint = new ImageFingerprintModel
        {
            Id = Guid.NewGuid(),
            Hash = "abc123",
            StudentId = "student-1",
            UploadRecordId = record.Id,
            ImageIndex = 0,
            OssPath = "uploads/s1/test.jpg",
            CreatedAt = DateTimeOffset.UtcNow
        };
        await _fingerprintRepo.AddRangeAsync(new List<ImageFingerprintModel> { fingerprint });
        await _unitOfWork.SaveChangesAsync();

        var request = new CheckImagesExistRequest
        {
            StudentId = "student-1"
        };
        request.ImageHashes.Add("abc123");

        var response = await service.CheckImagesExist(request, CreateContext());

        Assert.Single(response.Items);
        Assert.True(response.Items[0].Exists);
    }

    #endregion

    #region RotateUploadImage Tests

    [Fact]
    public async Task RotateUploadImage_WhenInvalidImageIndex_ShouldReturnFalse()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test.jpg" });

        var request = new RotateUploadImageRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-1",
            ImageIndex = 99,  // Invalid index
            Rotation = 1
        };

        var response = await service.RotateUploadImage(request, CreateContext());

        Assert.False(response.Success);
    }

    [Fact]
    public async Task RotateUploadImage_WhenInvalidRotation_ShouldReturnFalse()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test.jpg" });

        var request = new RotateUploadImageRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-1",
            ImageIndex = 0,
            Rotation = 5  // Invalid rotation (should be 0, 1, 2, or 3)
        };

        var response = await service.RotateUploadImage(request, CreateContext());

        Assert.False(response.Success);
    }

    [Fact]
    public async Task RotateUploadImage_WhenRotationZero_ShouldSucceed()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test.jpg" });

        var request = new RotateUploadImageRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-1",
            ImageIndex = 0,
            Rotation = 0  // 0 degrees = no rotation
        };

        var response = await service.RotateUploadImage(request, CreateContext());

        Assert.True(response.Success);
    }

    #endregion

    #region MarkUploadRecordAsReturned Tests

    [Fact]
    public async Task MarkUploadRecordAsReturned_WhenRecordExists_ShouldMarkReturned()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test.jpg" });

        var request = new MarkUploadRecordAsReturnedRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-1",
            Comments = "Returned for review"
        };

        var response = await service.MarkUploadRecordAsReturned(request, CreateContext());

        Assert.True(response.Success);
    }

    [Fact]
    public async Task MarkUploadRecordAsReturned_WhenStudentIdMismatch_ShouldReturnFalse()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test.jpg" });

        var request = new MarkUploadRecordAsReturnedRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-2",  // Different student
            Comments = "Returned for review"
        };

        var response = await service.MarkUploadRecordAsReturned(request, CreateContext());

        Assert.False(response.Success);
    }

    #endregion

    #region RemoveImagesFromRecord Tests

    [Fact]
    public async Task RemoveImagesFromRecord_WhenRecordExistsAndImagesRemoved_ShouldReturnSuccess()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test1.jpg", "uploads/s1/test2.jpg" });

        var request = new RemoveImagesFromRecordRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-1"
        };
        request.ImagePaths.Add("uploads/s1/test1.jpg");

        var response = await service.RemoveImagesFromRecord(request, CreateContext());

        Assert.True(response.Success);
        Assert.Equal(1, response.RemainingImageCount);
    }

    [Fact]
    public async Task RemoveImagesFromRecord_WhenProcessing_ShouldReturnFalse()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string> { "uploads/s1/test1.jpg" }, (int)DomainUploadStatus.Processing);

        var request = new RemoveImagesFromRecordRequest
        {
            RecordId = record.Id.ToString(),
            StudentId = "student-1"
        };
        request.ImagePaths.Add("uploads/s1/test1.jpg");

        var response = await service.RemoveImagesFromRecord(request, CreateContext());

        Assert.False(response.Success);
    }

    #endregion

    #region GetPresignedUrl Tests

    private static Stream CreateTestImageStream(int width = 100, int height = 100)
    {
        using var image = new Image<Rgb24>(width, height);
        var stream = new MemoryStream();
        image.SaveAsJpeg(stream);
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public async Task GetPresignedUrl_FullSize_ReturnsOriginalUrl()
    {
        var service = CreateService();
        var objectPath = "uploads/test/image.jpg";

        _ossServiceMock.Setup(x => x.ObjectExistsAsync(objectPath)).ReturnsAsync(true);
        _ossServiceMock.Setup(x => x.GetPresignedUrlAsync(objectPath, 3600)).ReturnsAsync("http://original-url");

        var request = new GetPresignedUrlRequest
        {
            ObjectPath = objectPath,
            Size = "full"
        };

        var response = await service.GetPresignedUrl(request, CreateContext());

        Assert.Equal("http://original-url", response.Url);
        Assert.Equal(3600, response.ExpirySeconds);
        _ossServiceMock.Verify(x => x.DownloadAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GetPresignedUrl_EmptySize_ReturnsOriginalUrl()
    {
        var service = CreateService();
        var objectPath = "uploads/test/image.jpg";

        _ossServiceMock.Setup(x => x.ObjectExistsAsync(objectPath)).ReturnsAsync(true);
        _ossServiceMock.Setup(x => x.GetPresignedUrlAsync(objectPath, 3600)).ReturnsAsync("http://original-url");

        var request = new GetPresignedUrlRequest
        {
            ObjectPath = objectPath,
            Size = ""
        };

        var response = await service.GetPresignedUrl(request, CreateContext());

        Assert.Equal("http://original-url", response.Url);
        Assert.Equal(3600, response.ExpirySeconds);
        _ossServiceMock.Verify(x => x.DownloadAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GetPresignedUrl_ThumbnailCached_ReturnsCachedUrl()
    {
        var service = CreateService();
        var objectPath = "uploads/test/image.jpg";
        var thumbnailPath = "uploads/thumbnails/test/image_small.jpg";

        _ossServiceMock.Setup(x => x.ObjectExistsAsync(objectPath)).ReturnsAsync(true);
        _ossServiceMock.Setup(x => x.ObjectExistsAsync(thumbnailPath)).ReturnsAsync(true);
        _ossServiceMock.Setup(x => x.GetPresignedUrlAsync(thumbnailPath, 3600)).ReturnsAsync("http://thumbnail-url");

        var request = new GetPresignedUrlRequest
        {
            ObjectPath = objectPath,
            Size = "small"
        };

        var response = await service.GetPresignedUrl(request, CreateContext());

        Assert.Equal("http://thumbnail-url", response.Url);
        Assert.Equal(3600, response.ExpirySeconds);
        _ossServiceMock.Verify(x => x.DownloadAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GetPresignedUrl_ThumbnailNotCached_GeneratesAndReturnsThumbnailUrl()
    {
        var service = CreateService();
        var objectPath = "uploads/test/image.jpg";
        var thumbnailPath = "uploads/thumbnails/test/image_small.jpg";

        _ossServiceMock.Setup(x => x.ObjectExistsAsync(objectPath)).ReturnsAsync(true);
        _ossServiceMock.Setup(x => x.ObjectExistsAsync(thumbnailPath)).ReturnsAsync(false);
        _ossServiceMock.Setup(x => x.DownloadAsync(objectPath)).ReturnsAsync(CreateTestImageStream());
        _ossServiceMock.Setup(x => x.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>(), OssBucket.Uploads, It.IsAny<string>()))
            .ReturnsAsync("uploads/thumbnails/test/image_small.jpg");
        _ossServiceMock.Setup(x => x.GetPresignedUrlAsync(thumbnailPath, 3600)).ReturnsAsync("http://thumbnail-url");

        var request = new GetPresignedUrlRequest
        {
            ObjectPath = objectPath,
            Size = "small"
        };

        var response = await service.GetPresignedUrl(request, CreateContext());

        Assert.Equal("http://thumbnail-url", response.Url);
        Assert.Equal(3600, response.ExpirySeconds);
        _ossServiceMock.Verify(x => x.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>(), OssBucket.Uploads, It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task GetPresignedUrl_ThumbnailGenerationFails_FallsBackToOriginal()
    {
        var service = CreateService();
        var objectPath = "uploads/test/image.jpg";
        var thumbnailPath = "uploads/thumbnails/test/image_small.jpg";

        _ossServiceMock.Setup(x => x.ObjectExistsAsync(objectPath)).ReturnsAsync(true);
        _ossServiceMock.Setup(x => x.ObjectExistsAsync(thumbnailPath)).ReturnsAsync(false);
        _ossServiceMock.Setup(x => x.DownloadAsync(objectPath)).ThrowsAsync(new Exception("Download failed"));
        _ossServiceMock.Setup(x => x.GetPresignedUrlAsync(objectPath, 3600)).ReturnsAsync("http://original-url");

        var request = new GetPresignedUrlRequest
        {
            ObjectPath = objectPath,
            Size = "small"
        };

        var response = await service.GetPresignedUrl(request, CreateContext());

        Assert.Equal("http://original-url", response.Url);
        Assert.Equal(3600, response.ExpirySeconds);
    }

    #endregion

    #region StageImage Tests

    [Fact]
    public async Task StageImage_WithValidData_ShouldUploadAndReturnPath()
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
            ImageData = Google.Protobuf.ByteString.CopyFrom(new byte[] { 0xFF, 0xD8, 0xFF }),
            ContentType = "image/jpeg"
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
    public async Task StageImage_WithEmptyData_ShouldReturnError()
    {
        var service = CreateService();

        var request = new StageImageRequest
        {
            ImageData = Google.Protobuf.ByteString.Empty
        };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.StageImage(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task StageImage_WhenOssUploadFails_ShouldReturnError()
    {
        var service = CreateService();

        _ossServiceMock.Setup(x => x.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                OssBucket.Uploads,
                It.IsAny<string>()))
            .ThrowsAsync(new Exception("OSS upload failed"));

        var request = new StageImageRequest
        {
            ImageData = Google.Protobuf.ByteString.CopyFrom(new byte[] { 0xFF, 0xD8, 0xFF })
        };

        var response = await service.StageImage(request, CreateContext());

        Assert.False(response.Success);
        Assert.Contains("暂存上传失败", response.ErrorMessage);
    }

    #endregion

    #region MigrateImagesToMistake Tests

    [Fact]
    public async Task MigrateImagesToMistake_WithSinglePath_ShouldCopyAndDelete()
    {
        var service = CreateService();

        _ossServiceMock.Setup(x => x.CopyObjectAsync("uploads/2025/img.jpg", "mistakes/2025/img.jpg"))
            .Returns(Task.CompletedTask);
        _ossServiceMock.Setup(x => x.DeleteAsync("uploads/2025/img.jpg"))
            .ReturnsAsync(true);

        var request = new MigrateImagesToMistakeRequest();
        request.SourcePaths.Add("uploads/2025/img.jpg");

        var response = await service.MigrateImagesToMistake(request, CreateContext());

        Assert.Single(response.Results);
        Assert.True(response.Results[0].Success);
        Assert.Equal("uploads/2025/img.jpg", response.Results[0].SourcePath);
        Assert.Equal("mistakes/2025/img.jpg", response.Results[0].NewPath);
        _ossServiceMock.Verify(x => x.CopyObjectAsync("uploads/2025/img.jpg", "mistakes/2025/img.jpg"), Times.Once);
        _ossServiceMock.Verify(x => x.DeleteAsync("uploads/2025/img.jpg"), Times.Once);
    }

    [Fact]
    public async Task MigrateImagesToMistake_WithMultiplePaths_ShouldMigrateAll()
    {
        var service = CreateService();

        _ossServiceMock.Setup(x => x.CopyObjectAsync(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);
        _ossServiceMock.Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        var request = new MigrateImagesToMistakeRequest();
        request.SourcePaths.Add("uploads/2025/img1.jpg");
        request.SourcePaths.Add("uploads/2025/img2.jpg");

        var response = await service.MigrateImagesToMistake(request, CreateContext());

        Assert.Equal(2, response.Results.Count);
        Assert.All(response.Results, r => Assert.True(r.Success));
        Assert.Equal("mistakes/2025/img1.jpg", response.Results[0].NewPath);
        Assert.Equal("mistakes/2025/img2.jpg", response.Results[1].NewPath);
        _ossServiceMock.Verify(x => x.CopyObjectAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Exactly(2));
        _ossServiceMock.Verify(x => x.DeleteAsync(It.IsAny<string>()), Times.Exactly(2));
    }

    [Fact]
    public async Task MigrateImagesToMistake_WithNonUploadsPath_ShouldReturnError()
    {
        var service = CreateService();

        var request = new MigrateImagesToMistakeRequest();
        request.SourcePaths.Add("mistakes/2025/img.jpg");

        var response = await service.MigrateImagesToMistake(request, CreateContext());

        Assert.Single(response.Results);
        Assert.False(response.Results[0].Success);
        Assert.Contains("uploads/", response.Results[0].ErrorMessage);
        _ossServiceMock.Verify(x => x.CopyObjectAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task MigrateImagesToMistake_WhenCopyFails_ShouldReturnPartialFailure()
    {
        var service = CreateService();

        _ossServiceMock.Setup(x => x.CopyObjectAsync("uploads/2025/fail.jpg", "mistakes/2025/fail.jpg"))
            .ThrowsAsync(new Exception("Copy failed"));
        _ossServiceMock.Setup(x => x.CopyObjectAsync("uploads/2025/ok.jpg", "mistakes/2025/ok.jpg"))
            .Returns(Task.CompletedTask);
        _ossServiceMock.Setup(x => x.DeleteAsync("uploads/2025/ok.jpg"))
            .ReturnsAsync(true);

        var request = new MigrateImagesToMistakeRequest();
        request.SourcePaths.Add("uploads/2025/fail.jpg");
        request.SourcePaths.Add("uploads/2025/ok.jpg");

        var response = await service.MigrateImagesToMistake(request, CreateContext());

        Assert.Equal(2, response.Results.Count);
        Assert.False(response.Results[0].Success);
        Assert.NotEmpty(response.Results[0].ErrorMessage);
        Assert.True(response.Results[1].Success);
        Assert.Equal("mistakes/2025/ok.jpg", response.Results[1].NewPath);
    }

    [Fact]
    public async Task MigrateImagesToMistake_WhenDeleteFails_ShouldStillReturnSuccess()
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

    #endregion
}
