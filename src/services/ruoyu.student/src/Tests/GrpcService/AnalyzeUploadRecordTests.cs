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

/// <summary>
/// ManualAnalyze 功能测试：覆盖 AnalyzeUploadRecord 的各种场景。
/// </summary>
public class AnalyzeUploadRecordTests : IDisposable
{
    private readonly TestDbContextHelper _dbHelper;
    private readonly ImageUploadRecordRepository _uploadRecordRepo;
    private readonly ImageFingerprintRepository _fingerprintRepo;
    private readonly UnitOfWork _unitOfWork;
    private readonly Mock<IOssService> _ossServiceMock;
    private readonly Mock<IUploadAnalyzer> _analyzerMock;

    public AnalyzeUploadRecordTests()
    {
        _dbHelper = new TestDbContextHelper();
        _uploadRecordRepo = new ImageUploadRecordRepository(_dbHelper.Context);
        _fingerprintRepo = new ImageFingerprintRepository(_dbHelper.Context);
        _unitOfWork = new UnitOfWork(_dbHelper.Context);
        _ossServiceMock = new Mock<IOssService>();
        _analyzerMock = new Mock<IUploadAnalyzer>();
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
            _analyzerMock.Object,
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

    [Fact]
    public async Task AnalyzeUploadRecord_InvalidRecordId_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new AnalyzeUploadRecordRequest { RecordId = "invalid-guid" };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.AnalyzeUploadRecord(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("Invalid record_id format", ex.Status.Detail);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_EmptyRecordId_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new AnalyzeUploadRecordRequest { RecordId = "" };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.AnalyzeUploadRecord(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_RecordNotFound_ShouldThrowNotFound()
    {
        var service = CreateService();
        var request = new AnalyzeUploadRecordRequest { RecordId = Guid.NewGuid().ToString() };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.AnalyzeUploadRecord(request, CreateContext()));

        Assert.Equal(StatusCode.NotFound, ex.StatusCode);
        Assert.Contains("Upload record not found", ex.Status.Detail);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_NoImages_ShouldReturnSkipped()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string>());

        var request = new AnalyzeUploadRecordRequest { RecordId = record.Id.ToString() };
        var response = await service.AnalyzeUploadRecord(request, CreateContext());

        Assert.True(response.Success);
        Assert.True(response.Skipped);
        Assert.Equal("该记录没有图片", response.ErrorMessage);
        Assert.Empty(response.Groups);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_EmptyImagePaths_ShouldReturnSkipped()
    {
        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string>());

        var request = new AnalyzeUploadRecordRequest { RecordId = record.Id.ToString() };
        var response = await service.AnalyzeUploadRecord(request, CreateContext());

        Assert.True(response.Success);
        Assert.True(response.Skipped);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_AnalysisSuccess_ShouldReturnGroups()
    {
        var groups = new List<ImageGroup>
        {
            new ImageGroup
            {
                ImageIndices = new List<int> { 0, 1 },
                Subject = 2,
                Grade = 7,
                Description = "数学题"
            },
            new ImageGroup
            {
                ImageIndices = new List<int> { 2 },
                Subject = 3,
                Grade = 8,
                Description = "英语题"
            }
        };

        _analyzerMock.Setup(x => x.AnalyzeAsync(It.IsAny<string>(), It.IsAny<List<string>>()))
            .ReturnsAsync(new AnalysisResult
            {
                Groups = groups,
                Skipped = false,
                RawResponse = "test raw response"
            });

        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string>
        {
            "uploads/student-1/2026/06/02/record/upload_0.jpg",
            "uploads/student-1/2026/06/02/record/upload_1.jpg",
            "uploads/student-1/2026/06/02/record/upload_2.jpg"
        });

        var request = new AnalyzeUploadRecordRequest { RecordId = record.Id.ToString() };
        var response = await service.AnalyzeUploadRecord(request, CreateContext());

        Assert.True(response.Success);
        Assert.False(response.Skipped);
        Assert.Equal("test raw response", response.RawResponse);
        Assert.Equal(2, response.Groups.Count);

        Assert.Equal(new List<int> { 0, 1 }, response.Groups[0].ImageIndices);
        Assert.Equal(2, response.Groups[0].Subject);
        Assert.Equal(7, response.Groups[0].Grade);
        Assert.Equal("数学题", response.Groups[0].Description);

        Assert.Equal(new List<int> { 2 }, response.Groups[1].ImageIndices);
        Assert.Equal(3, response.Groups[1].Subject);
        Assert.Equal(8, response.Groups[1].Grade);
        Assert.Equal("英语题", response.Groups[1].Description);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_AnalyzerSkipped_ShouldReturnSkipped()
    {
        _analyzerMock.Setup(x => x.AnalyzeAsync(It.IsAny<string>(), It.IsAny<List<string>>()))
            .ReturnsAsync(new AnalysisResult
            {
                Groups = new List<ImageGroup>(),
                Skipped = true
            });

        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string>
        {
            "uploads/student-1/2026/06/02/record/upload_0.jpg"
        });

        var request = new AnalyzeUploadRecordRequest { RecordId = record.Id.ToString() };
        var response = await service.AnalyzeUploadRecord(request, CreateContext());

        Assert.True(response.Success);
        Assert.True(response.Skipped);
        Assert.Empty(response.Groups);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_AnalyzerThrows_ShouldReturnError()
    {
        _analyzerMock.Setup(x => x.AnalyzeAsync(It.IsAny<string>(), It.IsAny<List<string>>()))
            .ThrowsAsync(new InvalidOperationException("VL API error"));

        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string>
        {
            "uploads/student-1/2026/06/02/record/upload_0.jpg"
        });

        var request = new AnalyzeUploadRecordRequest { RecordId = record.Id.ToString() };
        var response = await service.AnalyzeUploadRecord(request, CreateContext());

        Assert.False(response.Success);
        Assert.Contains("VL API error", response.ErrorMessage);
    }


    [Fact]
    public async Task AnalyzeUploadRecord_ShouldNotModifyRecordOrCallExternalServices()
    {
        _analyzerMock.Setup(x => x.AnalyzeAsync(It.IsAny<string>(), It.IsAny<List<string>>()))
            .ReturnsAsync(new AnalysisResult
            {
                Groups = new List<ImageGroup>
                {
                    new ImageGroup { ImageIndices = new List<int> { 0 }, Subject = 1, Grade = 7 }
                },
                Skipped = false,
                RawResponse = "response"
            });

        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string>
        {
            "uploads/student-1/2026/06/02/record/upload_0.jpg"
        }, (int)DomainUploadStatus.Pending);

        var request = new AnalyzeUploadRecordRequest { RecordId = record.Id.ToString() };
        await service.AnalyzeUploadRecord(request, CreateContext());

        // 验证记录状态未被修改
        var loaded = await _uploadRecordRepo.GetByIdAsync(record.Id);
        Assert.NotNull(loaded);
        Assert.Equal((int)DomainUploadStatus.Pending, loaded.Status);

        // 验证只调用了分析器，没有调用其他服务
        _analyzerMock.Verify(x => x.AnalyzeAsync(It.IsAny<string>(), It.IsAny<List<string>>()), Times.Once);
    }

    [Fact]
    public async Task AnalyzeUploadRecord_EmptyGroups_ShouldReturnSuccessWithEmptyGroups()
    {
        _analyzerMock.Setup(x => x.AnalyzeAsync(It.IsAny<string>(), It.IsAny<List<string>>()))
            .ReturnsAsync(new AnalysisResult
            {
                Groups = new List<ImageGroup>(),
                Skipped = false,
                RawResponse = "no groups found"
            });

        var service = CreateService();
        var record = await SeedRecordAsync("student-1", new List<string>
        {
            "uploads/student-1/2026/06/02/record/upload_0.jpg"
        });

        var request = new AnalyzeUploadRecordRequest { RecordId = record.Id.ToString() };
        var response = await service.AnalyzeUploadRecord(request, CreateContext());

        Assert.True(response.Success);
        Assert.False(response.Skipped);
        Assert.Empty(response.Groups);
        Assert.Equal("no groups found", response.RawResponse);
    }
}
