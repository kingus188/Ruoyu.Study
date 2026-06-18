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
using Xunit;
using DomainUploadStatus = Ruoyu.Study.Student.Domain.Services.UploadStatus;
using ProtoUploadStatus = Ruoyu.Study.Student.Contract.Protos.UploadStatus;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// UploadImagesByPaths 参数校验 UT：覆盖空路径列表、无效 objectPath、OSS 上传失败回滚、指纹去重逻辑。
/// </summary>
public class UploadImagesByPathsTests : IDisposable
{
    private readonly TestDbContextHelper _dbHelper;
    private readonly ImageUploadRecordRepository _uploadRecordRepo;
    private readonly ImageFingerprintRepository _fingerprintRepo;
    private readonly UnitOfWork _unitOfWork;
    private readonly Mock<IOssService> _ossServiceMock;

    public UploadImagesByPathsTests()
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
            mockAnalyzer.Object,
            Mock.Of<Microsoft.Extensions.Logging.ILogger<StudentLearningServiceImpl>>());
    }

    // ============================================================
    // 空路径列表
    // ============================================================

    [Fact]
    public async Task UploadImagesByPaths_EmptyStagingPaths_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new UploadImagesByPathsRequest
        {
            StudentId = "student-1",
            Comments = "Test"
            // StagingPaths 为空
        };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.UploadImagesByPaths(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("staging path", ex.Status.Detail.ToLower());
    }

    [Fact]
    public async Task UploadImagesByPaths_EmptyStudentId_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new UploadImagesByPathsRequest
        {
            StudentId = "",
            Comments = "Test"
        };
        request.StagingPaths.Add("uploads/staging/test.jpg");

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.UploadImagesByPaths(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("studentid", ex.Status.Detail.ToLower());
    }

    // ============================================================
    // 无效 objectPath（OSS 下载失败）
    // ============================================================

    [Fact]
    public async Task UploadImagesByPaths_InvalidObjectPath_DownloadThrows_ShouldPropagateError()
    {
        var service = CreateService();

        // 模拟 OSS 下载失败（无效路径）
        _ossServiceMock
            .Setup(x => x.DownloadAsync("invalid/path/nonexistent.jpg"))
            .ThrowsAsync(new Exception("Object not found in OSS"));

        var request = new UploadImagesByPathsRequest
        {
            StudentId = "student-1",
            Comments = "Test invalid path"
        };
        request.StagingPaths.Add("invalid/path/nonexistent.jpg");

        // 应传播异常
        var ex = await Assert.ThrowsAsync<Exception>(() =>
            service.UploadImagesByPaths(request, CreateContext()));
        Assert.Contains("Object not found", ex.Message);
    }

    // ============================================================
    // OSS 上传失败回滚
    // ============================================================

    [Fact]
    public async Task UploadImagesByPaths_OssCopyFails_ShouldRollbackAndThrow()
    {
        var service = CreateService();

        // 模拟下载成功
        var imageData = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10 };
        _ossServiceMock
            .Setup(x => x.DownloadAsync(It.IsAny<string>()))
            .ReturnsAsync(new System.IO.MemoryStream(imageData));

        // 模拟 CopyObject 失败
        _ossServiceMock
            .Setup(x => x.CopyObjectAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ThrowsAsync(new Exception("OSS copy failed"));

        // 模拟 Delete 用于回滚
        _ossServiceMock
            .Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        var request = new UploadImagesByPathsRequest
        {
            StudentId = "student-1",
            Comments = "Test rollback"
        };
        request.StagingPaths.Add("uploads/staging/test1.jpg");

        // 应抛出异常
        await Assert.ThrowsAsync<Exception>(() =>
            service.UploadImagesByPaths(request, CreateContext()));

        // 验证没有记录被保存
        var records = await _uploadRecordRepo.GetListAsync("student-1", -1, 1, 10);
        Assert.Empty(records.Items);
    }

    // ============================================================
    // 指纹去重逻辑
    // ============================================================

    [Fact]
    public async Task UploadImagesByPaths_DuplicateImagesInSameBatch_ShouldReturnFailureWithDuplicates()
    {
        var service = CreateService();

        // 使用相同的图片数据（产生相同的 SHA256 hash）
        var sameImageData = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x00, 0x20 };
        _ossServiceMock
            .Setup(x => x.DownloadAsync("uploads/staging/img1.jpg"))
            .ReturnsAsync(new System.IO.MemoryStream(sameImageData));
        _ossServiceMock
            .Setup(x => x.DownloadAsync("uploads/staging/img2.jpg"))
            .ReturnsAsync(new System.IO.MemoryStream(sameImageData));

        var request = new UploadImagesByPathsRequest
        {
            StudentId = "student-1",
            Comments = "Test batch dedup"
        };
        request.StagingPaths.Add("uploads/staging/img1.jpg");
        request.StagingPaths.Add("uploads/staging/img2.jpg");

        var response = await service.UploadImagesByPaths(request, CreateContext());

        // 批次内去重应返回失败
        Assert.False(response.Success);
        Assert.NotEmpty(response.Duplicates);
    }

    [Fact]
    public async Task UploadImagesByPaths_DuplicateWithExistingRecord_ShouldReturnDuplicates()
    {
        // 先创建一条已有记录
        var existingRecord = new ImageUploadRecordModel
        {
            Id = Guid.NewGuid(),
            StudentId = "student-1",
            Status = (int)DomainUploadStatus.Pending,
            ImagePaths = new List<string> { "uploads/existing/img.jpg" },
            ImageRotations = new List<int>(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        await _uploadRecordRepo.AddAsync(existingRecord);

        // 添加已有指纹
        var imageData = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08 };
        using var stream = new System.IO.MemoryStream(imageData);
        var hash = await ComputeHashAsync(imageData);

        var fingerprint = new ImageFingerprintModel
        {
            Id = Guid.NewGuid(),
            Hash = hash,
            StudentId = "student-1",
            UploadRecordId = existingRecord.Id,
            ImageIndex = 0,
            OssPath = "uploads/existing/img.jpg",
            CreatedAt = DateTimeOffset.UtcNow
        };
        await _fingerprintRepo.AddRangeAsync(new List<ImageFingerprintModel> { fingerprint });
        await _unitOfWork.SaveChangesAsync();

        // 重新创建 service 以使用已持久化的数据
        var service = CreateService();

        // 模拟下载返回与已有记录相同的图片数据
        _ossServiceMock
            .Setup(x => x.DownloadAsync("uploads/staging/duplicate.jpg"))
            .ReturnsAsync(new System.IO.MemoryStream(imageData));

        var request = new UploadImagesByPathsRequest
        {
            StudentId = "student-1",
            Comments = "Test existing dedup"
        };
        request.StagingPaths.Add("uploads/staging/duplicate.jpg");

        var response = await service.UploadImagesByPaths(request, CreateContext());

        // 与已有记录重复应返回失败
        Assert.False(response.Success);
        Assert.NotEmpty(response.Duplicates);
        Assert.Equal(existingRecord.Id.ToString(), response.Duplicates[0].UploadRecordId);
    }

    [Fact]
    public async Task UploadImagesByPaths_UniqueImages_ShouldSucceed()
    {
        var service = CreateService();

        // 使用不同的图片数据
        var imageData1 = new byte[] { 0x01, 0x02, 0x03, 0x04 };
        var imageData2 = new byte[] { 0x05, 0x06, 0x07, 0x08 };

        _ossServiceMock
            .Setup(x => x.DownloadAsync("uploads/staging/unique1.jpg"))
            .ReturnsAsync(new System.IO.MemoryStream(imageData1));
        _ossServiceMock
            .Setup(x => x.DownloadAsync("uploads/staging/unique2.jpg"))
            .ReturnsAsync(new System.IO.MemoryStream(imageData2));

        _ossServiceMock
            .Setup(x => x.CopyObjectAsync(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);
        _ossServiceMock
            .Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        var request = new UploadImagesByPathsRequest
        {
            StudentId = "student-1",
            Comments = "Test unique images"
        };
        request.StagingPaths.Add("uploads/staging/unique1.jpg");
        request.StagingPaths.Add("uploads/staging/unique2.jpg");

        var response = await service.UploadImagesByPaths(request, CreateContext());

        Assert.True(response.Success);
        Assert.NotNull(response.Record);
        Assert.Equal("student-1", response.Record.StudentId);
        Assert.Empty(response.Duplicates);
    }

    private static async Task<string> ComputeHashAsync(byte[] data)
    {
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var hashBytes = await sha256.ComputeHashAsync(new System.IO.MemoryStream(data));
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }
}
