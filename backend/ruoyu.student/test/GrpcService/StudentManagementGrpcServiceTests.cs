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

namespace Ruoyu.Study.Student.Domain.Tests;

public class StudentManagementGrpcServiceTests : IDisposable
{
    private readonly TestDbContextHelper _dbHelper;
    private readonly ImageUploadRecordRepository _uploadRecordRepo;
    private readonly ImageFingerprintRepository _fingerprintRepo;
    private readonly UnitOfWork _unitOfWork;

    public StudentManagementGrpcServiceTests()
    {
        _dbHelper = new TestDbContextHelper();
        _uploadRecordRepo = new ImageUploadRecordRepository(_dbHelper.Context);
        _fingerprintRepo = new ImageFingerprintRepository(_dbHelper.Context);
        _unitOfWork = new UnitOfWork(_dbHelper.Context);
    }

    public void Dispose() => _dbHelper.Dispose();

    private ServerCallContext CreateContext()
    {
        return TestServerCallContextImpl.Create(
            requestHeaders: new Metadata(),
            cancellationToken: CancellationToken.None);
    }

    private StudentManagementGrpcServiceImpl CreateService(
        IUploadAnalyzer? analyzer = null)
    {
        return CreateService(analyzer: analyzer, ossService: Mock.Of<IOssService>());
    }

    private StudentManagementGrpcServiceImpl CreateServiceWithOss(IOssService ossService)
    {
        return CreateService(analyzer: null, ossService: ossService);
    }

    private StudentManagementGrpcServiceImpl CreateService(
        IUploadAnalyzer? analyzer, IOssService ossService)
    {
        var mockProfileRepo = Mock.Of<IStudentProfileRepository>();
        var mockMappingRepo = Mock.Of<IStudentUserMappingRepository>();
        var mockOpenSubjectRepo = Mock.Of<IStudentOpenSubjectRepository>();
        var mockFingerprintRepo = Mock.Of<IImageFingerprintRepository>();
        var mockAnalysisQueue = Mock.Of<IUploadAnalysisQueue>();
        var mockVlOptions = Microsoft.Extensions.Options.Options.Create(new VlAnalyzerOptions());

        var uploadDomainService = new ImageUploadDomainService(
            _uploadRecordRepo,
            mockFingerprintRepo,
            _unitOfWork,
            ossService,
            mockAnalysisQueue,
            mockVlOptions,
            Mock.Of<Microsoft.Extensions.Logging.ILogger<ImageUploadDomainService>>());

        return new StudentManagementGrpcServiceImpl(
            new StudentProfileDomainService(mockProfileRepo, mockMappingRepo, Mock.Of<IUnitOfWork>()),
            new StudentUserMappingDomainService(mockMappingRepo, mockProfileRepo, Mock.Of<IUnitOfWork>()),
            new StudentOpenSubjectDomainService(mockOpenSubjectRepo),
            _uploadRecordRepo,
            _fingerprintRepo,
            ossService,
            _unitOfWork,
            analyzer ?? Mock.Of<IUploadAnalyzer>(),
            uploadDomainService);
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

    [Fact]
    public async Task AnalyzeUploadRecord_WhenRecordIdIsEmpty_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new AnalyzeUploadRecordRequest { RecordId = "" };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.AnalyzeUploadRecord(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_WhenRecordNotFound_ShouldReturnFalse()
    {
        var service = CreateService();
        var request = new AnalyzeUploadRecordRequest { RecordId = Guid.NewGuid().ToString() };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.AnalyzeUploadRecord(request, CreateContext()));

        Assert.Equal(StatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_WhenNoImages_ShouldReturnSkippedTrue()
    {
        var record = await SeedRecordAsync("s1", new List<string>());
        var service = CreateService();
        var request = new AnalyzeUploadRecordRequest { RecordId = record.Id.ToString() };

        var response = await service.AnalyzeUploadRecord(request, CreateContext());

        Assert.True(response.Success);
        Assert.True(response.Skipped);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_WhenAnalysisFails_ShouldReturnFalse()
    {
        var record = await SeedRecordAsync("s1", new List<string> { "uploads/s1/1.jpg" });

        var mockAnalyzer = new Mock<IUploadAnalyzer>();
        mockAnalyzer.Setup(x => x.AnalyzeAsync(It.IsAny<string>(), It.IsAny<List<string>>()))
            .ThrowsAsync(new InvalidOperationException("Analysis engine unavailable"));

        var service = CreateService(analyzer: mockAnalyzer.Object);
        var request = new AnalyzeUploadRecordRequest { RecordId = record.Id.ToString() };

        var response = await service.AnalyzeUploadRecord(request, CreateContext());

        Assert.False(response.Success);
        Assert.Equal("Analysis engine unavailable", response.ErrorMessage);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_WhenRecordNotFound_ShouldThrowNotFound()
    {
        var service = CreateService();
        var request = new AnalyzeUploadRecordRequest { RecordId = Guid.NewGuid().ToString() };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.AnalyzeUploadRecord(request, CreateContext()));

        Assert.Equal(StatusCode.NotFound, ex.StatusCode);
        Assert.Contains("not found", ex.Status.Detail);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_WhenInvalidGuidFormat_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new AnalyzeUploadRecordRequest { RecordId = "not-a-guid" };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.AnalyzeUploadRecord(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_WhenRecordHasNoImages_ShouldReturnSkipped()
    {
        var record = await SeedRecordAsync("s1", new List<string>());
        var service = CreateService();
        var request = new AnalyzeUploadRecordRequest { RecordId = record.Id.ToString() };

        var response = await service.AnalyzeUploadRecord(request, CreateContext());

        Assert.True(response.Success);
        Assert.True(response.Skipped);
        Assert.Equal("该记录没有图片", response.ErrorMessage);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_WhenAnalyzerReturnsGroups_ShouldReturnGroups()
    {
        var record = await SeedRecordAsync("s1", new List<string> { "uploads/s1/1.jpg", "uploads/s1/2.jpg" });

        var groups = new List<ImageGroup>
        {
            new ImageGroup { ImageIndices = new List<int> { 0 }, Subject = 1, Grade = 7, Description = "数学第一题" },
            new ImageGroup { ImageIndices = new List<int> { 1 }, Subject = 3, Grade = 8, Description = "英语第二题" }
        };
        var analysisResult = new AnalysisResult
        {
            Groups = groups,
            Skipped = false,
            RawResponse = "{\"choices\":[{\"message\":{\"content\":\"test\"}}]}"
        };

        var mockAnalyzer = new Mock<IUploadAnalyzer>();
        mockAnalyzer.Setup(x => x.AnalyzeAsync("s1", It.IsAny<List<string>>())).ReturnsAsync(analysisResult);

        var service = CreateService(analyzer: mockAnalyzer.Object);
        var request = new AnalyzeUploadRecordRequest { RecordId = record.Id.ToString() };

        var response = await service.AnalyzeUploadRecord(request, CreateContext());

        Assert.True(response.Success);
        Assert.False(response.Skipped);
        Assert.Equal(2, response.Groups.Count);
        Assert.Equal(1, response.Groups[0].Subject);
        Assert.Equal(7, response.Groups[0].Grade);
        Assert.Equal("数学第一题", response.Groups[0].Description);
        Assert.Single(response.Groups[0].ImageIndices);
        Assert.Equal(0, response.Groups[0].ImageIndices[0]);
        Assert.Equal("{\"choices\":[{\"message\":{\"content\":\"test\"}}]}", response.RawResponse);

        mockAnalyzer.Verify(x => x.AnalyzeAsync("s1", It.IsAny<List<string>>()), Times.Once);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_WhenAnalyzerReturnsEmptyGroups_ShouldReturnEmptyGroups()
    {
        var record = await SeedRecordAsync("s1", new List<string> { "uploads/s1/1.jpg" });

        var analysisResult = new AnalysisResult
        {
            Groups = new List<ImageGroup>(),
            Skipped = false,
            RawResponse = "{\"choices\":[{\"message\":{\"content\":\"\"}}]}"
        };

        var mockAnalyzer = new Mock<IUploadAnalyzer>();
        mockAnalyzer.Setup(x => x.AnalyzeAsync(It.IsAny<string>(), It.IsAny<List<string>>())).ReturnsAsync(analysisResult);

        var service = CreateService(analyzer: mockAnalyzer.Object);
        var request = new AnalyzeUploadRecordRequest { RecordId = record.Id.ToString() };

        var response = await service.AnalyzeUploadRecord(request, CreateContext());

        Assert.True(response.Success);
        Assert.False(response.Skipped);
        Assert.Empty(response.Groups);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_WhenAnalyzerThrows_ShouldReturnFailure()
    {
        var record = await SeedRecordAsync("s1", new List<string> { "uploads/s1/1.jpg" });

        var mockAnalyzer = new Mock<IUploadAnalyzer>();
        mockAnalyzer.Setup(x => x.AnalyzeAsync(It.IsAny<string>(), It.IsAny<List<string>>()))
            .ThrowsAsync(new InvalidOperationException("VL service down"));

        var service = CreateService(analyzer: mockAnalyzer.Object);
        var request = new AnalyzeUploadRecordRequest { RecordId = record.Id.ToString() };

        var response = await service.AnalyzeUploadRecord(request, CreateContext());

        Assert.False(response.Success);
        Assert.Equal("VL service down", response.ErrorMessage);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_WhenAnalyzerSkips_ShouldReturnSkipped()
    {
        var record = await SeedRecordAsync("s1", new List<string> { "uploads/s1/1.jpg" });

        var analysisResult = new AnalysisResult
        {
            Groups = new List<ImageGroup>(),
            Skipped = true,
            RawResponse = null
        };

        var mockAnalyzer = new Mock<IUploadAnalyzer>();
        mockAnalyzer.Setup(x => x.AnalyzeAsync(It.IsAny<string>(), It.IsAny<List<string>>())).ReturnsAsync(analysisResult);

        var service = CreateService(analyzer: mockAnalyzer.Object);
        var request = new AnalyzeUploadRecordRequest { RecordId = record.Id.ToString() };

        var response = await service.AnalyzeUploadRecord(request, CreateContext());

        Assert.True(response.Success);
        Assert.True(response.Skipped);
    }

    [Fact]
    public async Task CreateStudent_WhenGradeIsUnspecified_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new CreateStudentRequest
        {
            Name = "Test Student",
            Grade = Contract.Protos.Grade.Unspecified
        };
        request.IdentityAccountIds.Add(Guid.NewGuid().ToString());

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.CreateStudent(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("Grade is required", ex.Status.Detail);
    }

    [Fact]
    public async Task UpdateStudent_WhenGradeIsZero_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new UpdateStudentRequest
        {
            StudentId = Guid.NewGuid().ToString(),
            Name = "Test Student",
            Grade = Contract.Protos.Grade.Unspecified
        };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.UpdateStudent(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("Grade is required", ex.Status.Detail);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_ShouldNotModifyRecordStatus()
    {
        var record = await SeedRecordAsync("s1", new List<string> { "uploads/s1/1.jpg" });

        var analysisResult = new AnalysisResult
        {
            Groups = new List<ImageGroup>
            {
                new ImageGroup { ImageIndices = new List<int> { 0 }, Subject = 1, Grade = 7 }
            },
            Skipped = false
        };

        var mockAnalyzer = new Mock<IUploadAnalyzer>();
        mockAnalyzer.Setup(x => x.AnalyzeAsync(It.IsAny<string>(), It.IsAny<List<string>>())).ReturnsAsync(analysisResult);

        var service = CreateService(analyzer: mockAnalyzer.Object);
        var request = new AnalyzeUploadRecordRequest { RecordId = record.Id.ToString() };

        await service.AnalyzeUploadRecord(request, CreateContext());

        // Verify analyzer was called
        mockAnalyzer.Verify(x => x.AnalyzeAsync("s1", It.IsAny<List<string>>()), Times.Once);

        // Verify record status is unchanged (analyze does NOT submit mistakes)
        var updated = await _uploadRecordRepo.GetByIdAsync(record.Id);
        Assert.NotNull(updated);
        Assert.Equal((int)DomainUploadStatus.Pending, updated.Status);
    }

    [Fact]
    public async Task DeleteOssObject_WhenPathStartsWithUploads_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new DeleteOssObjectRequest { ObjectPath = "uploads/student-1/test.jpg" };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.DeleteOssObject(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("uploads bucket", ex.Status.Detail);
    }

    [Fact]
    public async Task DeleteOssObject_WhenPathIsNotUploads_ShouldSucceed()
    {
        var mockOss = new Mock<IOssService>();
        mockOss.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);

        var service = CreateServiceWithOss(mockOss.Object);
        var request = new DeleteOssObjectRequest { ObjectPath = "mistakes/student-1/test.jpg" };

        var response = await service.DeleteOssObject(request, CreateContext());

        Assert.True(response.Success);
    }

    [Fact]
    public async Task MoveOssObject_WhenSourcePathIsEmpty_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new MoveOssObjectRequest { SourcePath = "", DestBucket = Contract.Protos.OssBucket.Mistakes };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.MoveOssObject(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task MoveOssObject_WhenDestBucketIsUploads_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new MoveOssObjectRequest
        {
            SourcePath = "uploads/s1/test.jpg",
            DestBucket = Contract.Protos.OssBucket.Uploads
        };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.MoveOssObject(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task MoveOssObject_WhenValidRequest_ShouldMoveAndReturnNewPath()
    {
        var mockOss = new Mock<IOssService>();
        mockOss.Setup(x => x.CopyObjectAsync(It.IsAny<string>(), It.IsAny<string>())).Returns(Task.CompletedTask);
        mockOss.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);

        var service = CreateServiceWithOss(mockOss.Object);
        var request = new MoveOssObjectRequest
        {
            SourcePath = "uploads/s1/2024/01/test.jpg",
            DestBucket = Contract.Protos.OssBucket.Mistakes
        };

        var response = await service.MoveOssObject(request, CreateContext());

        Assert.True(response.Success);
        Assert.Equal("mistakes/s1/2024/01/test.jpg", response.NewPath);
        mockOss.Verify(x => x.CopyObjectAsync("uploads/s1/2024/01/test.jpg", "mistakes/s1/2024/01/test.jpg"), Times.Once);
        mockOss.Verify(x => x.DeleteAsync("uploads/s1/2024/01/test.jpg"), Times.Once);
    }

    // ========== AdminDeleteUploadRecord Tests ==========

    [Fact]
    public async Task AdminDeleteUploadRecord_WhenRecordIdIsEmpty_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new AdminDeleteUploadRecordRequest { RecordId = "" };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.AdminDeleteUploadRecord(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task AdminDeleteUploadRecord_WhenRecordNotFound_ShouldReturnFalse()
    {
        var service = CreateService();
        var request = new AdminDeleteUploadRecordRequest { RecordId = Guid.NewGuid().ToString() };

        var response = await service.AdminDeleteUploadRecord(request, CreateContext());

        Assert.False(response.Success);
    }

    [Fact]
    public async Task AdminDeleteUploadRecord_WhenRecordIsProcessing_ShouldReturnFalse()
    {
        var record = await SeedRecordAsync("s1", new List<string> { "uploads/s1/1.jpg" }, status: (int)DomainUploadStatus.Processing);
        var service = CreateService();
        var request = new AdminDeleteUploadRecordRequest { RecordId = record.Id.ToString() };

        var response = await service.AdminDeleteUploadRecord(request, CreateContext());

        Assert.False(response.Success);
    }

    [Fact]
    public async Task AdminDeleteUploadRecord_WhenRecordIsPending_ShouldDeleteRecord()
    {
        var record = await SeedRecordAsync("s1", new List<string> { "uploads/s1/1.jpg" }, status: (int)DomainUploadStatus.Pending);

        var mockOss = new Mock<IOssService>();
        mockOss.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);

        var service = CreateServiceWithOss(mockOss.Object);
        var request = new AdminDeleteUploadRecordRequest { RecordId = record.Id.ToString(), DeleteOssFiles = true };

        var response = await service.AdminDeleteUploadRecord(request, CreateContext());

        Assert.True(response.Success);
        var deleted = await _uploadRecordRepo.GetByIdAsync(record.Id);
        Assert.Null(deleted);
    }

    // ========== AdminResetUploadRecordStatus Tests ==========

    [Fact]
    public async Task AdminResetUploadRecordStatus_WhenRecordIdIsEmpty_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new AdminResetUploadRecordStatusRequest { RecordId = "", TargetStatus = Contract.Protos.UploadStatus.Pending };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.AdminResetUploadRecordStatus(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task AdminResetUploadRecordStatus_WhenTargetStatusIsUnspecified_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new AdminResetUploadRecordStatusRequest { RecordId = Guid.NewGuid().ToString(), TargetStatus = Contract.Protos.UploadStatus.Unspecified };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.AdminResetUploadRecordStatus(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task AdminResetUploadRecordStatus_WhenRecordNotFound_ShouldReturnFalse()
    {
        var service = CreateService();
        var request = new AdminResetUploadRecordStatusRequest { RecordId = Guid.NewGuid().ToString(), TargetStatus = Contract.Protos.UploadStatus.Pending };

        var response = await service.AdminResetUploadRecordStatus(request, CreateContext());

        Assert.False(response.Success);
    }

    [Fact]
    public async Task AdminResetUploadRecordStatus_WhenRecordIsFailed_ShouldResetToPending()
    {
        var record = await SeedRecordAsync("s1", new List<string> { "uploads/s1/1.jpg" }, status: (int)DomainUploadStatus.Failed);
        var service = CreateService();
        var request = new AdminResetUploadRecordStatusRequest { RecordId = record.Id.ToString(), TargetStatus = Contract.Protos.UploadStatus.Pending };

        var response = await service.AdminResetUploadRecordStatus(request, CreateContext());

        Assert.True(response.Success);
        var updated = await _uploadRecordRepo.GetByIdAsync(record.Id);
        Assert.NotNull(updated);
        Assert.Equal((int)DomainUploadStatus.Pending, updated.Status);
    }

    // ========== AdminRemoveImageFromRecord Tests ==========

    [Fact]
    public async Task AdminRemoveImageFromRecord_WhenRecordIdIsEmpty_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new AdminRemoveImageFromRecordRequest { RecordId = "" };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.AdminRemoveImageFromRecord(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task AdminRemoveImageFromRecord_WhenNoImagePaths_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new AdminRemoveImageFromRecordRequest { RecordId = Guid.NewGuid().ToString() };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.AdminRemoveImageFromRecord(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task AdminRemoveImageFromRecord_WhenRecordNotFound_ShouldReturnFalse()
    {
        var service = CreateService();
        var request = new AdminRemoveImageFromRecordRequest { RecordId = Guid.NewGuid().ToString() };
        request.ImagePaths.Add("uploads/s1/1.jpg");

        var response = await service.AdminRemoveImageFromRecord(request, CreateContext());

        Assert.False(response.Success);
    }

    [Fact]
    public async Task AdminRemoveImageFromRecord_WhenRemovingSomeImages_ShouldUpdateRecord()
    {
        var record = await SeedRecordAsync("s1", new List<string> { "uploads/s1/1.jpg", "uploads/s1/2.jpg" }, status: (int)DomainUploadStatus.Pending);

        var mockOss = new Mock<IOssService>();
        mockOss.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);

        var service = CreateServiceWithOss(mockOss.Object);
        var request = new AdminRemoveImageFromRecordRequest { RecordId = record.Id.ToString() };
        request.ImagePaths.Add("uploads/s1/1.jpg");

        var response = await service.AdminRemoveImageFromRecord(request, CreateContext());

        Assert.True(response.Success);
        Assert.False(response.RecordDeleted);
        Assert.Equal(1, response.RemainingImageCount);

        var updated = await _uploadRecordRepo.GetByIdAsync(record.Id);
        Assert.NotNull(updated);
        Assert.Single(updated.ImagePaths);
        Assert.Equal("uploads/s1/2.jpg", updated.ImagePaths[0]);
    }

    [Fact]
    public async Task AdminRemoveImageFromRecord_WhenRemovingAllImages_ShouldDeleteRecord()
    {
        var record = await SeedRecordAsync("s1", new List<string> { "uploads/s1/1.jpg" }, status: (int)DomainUploadStatus.Pending);

        var mockOss = new Mock<IOssService>();
        mockOss.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);

        var service = CreateServiceWithOss(mockOss.Object);
        var request = new AdminRemoveImageFromRecordRequest { RecordId = record.Id.ToString() };
        request.ImagePaths.Add("uploads/s1/1.jpg");

        var response = await service.AdminRemoveImageFromRecord(request, CreateContext());

        Assert.True(response.Success);
        Assert.True(response.RecordDeleted);
        Assert.Equal(0, response.RemainingImageCount);

        var deleted = await _uploadRecordRepo.GetByIdAsync(record.Id);
        Assert.Null(deleted);
    }

    // ========== AdminCompleteUploadReviewAsUnderReview Tests ==========

    [Fact]
    public async Task AdminCompleteUploadReviewAsUnderReview_WhenRecordIdIsEmpty_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new AdminCompleteUploadReviewRequest { RecordId = "" };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.AdminCompleteUploadReviewAsUnderReview(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task AdminCompleteUploadReviewAsUnderReview_WhenRecordNotFound_ShouldReturnTrue()
    {
        var service = CreateService();
        var request = new AdminCompleteUploadReviewRequest { RecordId = Guid.NewGuid().ToString() };

        var response = await service.AdminCompleteUploadReviewAsUnderReview(request, CreateContext());

        Assert.True(response.Success);
    }

    [Fact]
    public async Task AdminCompleteUploadReviewAsUnderReview_WhenRecordHasNoImages_ShouldDeleteRecord()
    {
        var record = await SeedRecordAsync("s1", new List<string>(), status: (int)DomainUploadStatus.UnderReview);
        var service = CreateService();
        var request = new AdminCompleteUploadReviewRequest { RecordId = record.Id.ToString() };

        var response = await service.AdminCompleteUploadReviewAsUnderReview(request, CreateContext());

        Assert.True(response.Success);
        var deleted = await _uploadRecordRepo.GetByIdAsync(record.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task AdminCompleteUploadReviewAsUnderReview_WhenRecordStillHasImages_ShouldReturnFalse()
    {
        var record = await SeedRecordAsync("s1", new List<string> { "uploads/s1/1.jpg" }, status: (int)DomainUploadStatus.UnderReview);
        var service = CreateService();
        var request = new AdminCompleteUploadReviewRequest { RecordId = record.Id.ToString() };

        var response = await service.AdminCompleteUploadReviewAsUnderReview(request, CreateContext());

        Assert.False(response.Success);
    }

    // ========== ListOssObjects Prefix Tests ==========

    [Fact]
    public async Task ListOssObjects_WithPrefix_ShouldPassPrefixToOssService()
    {
        var mockOss = new Mock<IOssService>();
        mockOss.Setup(x => x.ListObjectsWithBucketAsync(It.IsAny<Ruoyu.Study.Common.Oss.OssBucket>(), It.IsAny<string?>()))
            .ReturnsAsync(new List<Ruoyu.Study.Common.Oss.OssObjectInfo>());

        var service = CreateServiceWithOss(mockOss.Object);
        var request = new ListOssObjectsRequest { Bucket = Contract.Protos.OssBucket.Mistakes, Prefix = "student-1/" };

        await service.ListOssObjects(request, CreateContext());

        mockOss.Verify(x => x.ListObjectsWithBucketAsync(Ruoyu.Study.Common.Oss.OssBucket.Mistakes, "student-1/"), Times.Once);
    }

    [Fact]
    public async Task ListOssObjects_WithoutPrefix_ShouldPassNullToOssService()
    {
        var mockOss = new Mock<IOssService>();
        mockOss.Setup(x => x.ListObjectsWithBucketAsync(It.IsAny<Ruoyu.Study.Common.Oss.OssBucket>(), It.IsAny<string?>()))
            .ReturnsAsync(new List<Ruoyu.Study.Common.Oss.OssObjectInfo>());

        var service = CreateServiceWithOss(mockOss.Object);
        var request = new ListOssObjectsRequest { Bucket = Contract.Protos.OssBucket.Mistakes };

        await service.ListOssObjects(request, CreateContext());

        mockOss.Verify(x => x.ListObjectsWithBucketAsync(Ruoyu.Study.Common.Oss.OssBucket.Mistakes, null), Times.Once);
    }

    [Fact]
    public async Task ListOssObjects_WithEmptyPrefix_ShouldPassNullToOssService()
    {
        var mockOss = new Mock<IOssService>();
        mockOss.Setup(x => x.ListObjectsWithBucketAsync(It.IsAny<Ruoyu.Study.Common.Oss.OssBucket>(), It.IsAny<string?>()))
            .ReturnsAsync(new List<Ruoyu.Study.Common.Oss.OssObjectInfo>());

        var service = CreateServiceWithOss(mockOss.Object);
        var request = new ListOssObjectsRequest { Bucket = Contract.Protos.OssBucket.Mistakes, Prefix = "" };

        await service.ListOssObjects(request, CreateContext());

        mockOss.Verify(x => x.ListObjectsWithBucketAsync(Ruoyu.Study.Common.Oss.OssBucket.Mistakes, null), Times.Once);
    }
}
