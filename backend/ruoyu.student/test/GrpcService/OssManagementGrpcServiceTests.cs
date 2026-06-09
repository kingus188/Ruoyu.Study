using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Moq;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Contract.Protos;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;
using CommonOssBucket = Ruoyu.Study.Common.Oss.OssBucket;
using CommonOssObjectInfo = Ruoyu.Study.Common.Oss.OssObjectInfo;
using ProtoOssBucket = Ruoyu.Study.Student.Contract.Protos.OssBucket;

namespace Ruoyu.Study.Student.Domain.Tests;

public class OssManagementGrpcServiceTests : IDisposable
{
    private readonly TestDbContextHelper _dbHelper;
    private readonly ImageUploadRecordRepository _uploadRecordRepo;
    private readonly ImageFingerprintRepository _fingerprintRepo;
    private readonly UnitOfWork _unitOfWork;

    public OssManagementGrpcServiceTests()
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

    private StudentManagementGrpcServiceImpl CreateService(IOssService? ossService = null)
    {
        var mockProfileRepo = Mock.Of<IStudentProfileRepository>();
        var mockMappingRepo = Mock.Of<IStudentUserMappingRepository>();
        var mockOpenSubjectRepo = Mock.Of<IStudentOpenSubjectRepository>();

        return new StudentManagementGrpcServiceImpl(
            new StudentProfileDomainService(mockProfileRepo, mockMappingRepo, Mock.Of<IUnitOfWork>()),
            new StudentUserMappingDomainService(mockMappingRepo, mockProfileRepo, Mock.Of<IUnitOfWork>()),
            new StudentOpenSubjectDomainService(mockOpenSubjectRepo),
            _uploadRecordRepo,
            _fingerprintRepo,
            ossService ?? Mock.Of<IOssService>(),
            _unitOfWork,
            Mock.Of<IUploadAnalyzer>(),
            Mock.Of<ILogger<StudentManagementGrpcServiceImpl>>());
    }

    [Fact]
    public async Task ListOssObjects_WhenBucketIsUploads_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new ListOssObjectsRequest { Bucket = ProtoOssBucket.Uploads };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.ListOssObjects(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("Uploads", ex.Status.Detail);
    }

    [Fact]
    public async Task ListOssObjects_WhenBucketIsMistakes_ShouldReturnObjects()
    {
        var mockOss = new Mock<IOssService>();
        mockOss.Setup(x => x.ListObjectsWithBucketAsync(It.IsAny<CommonOssBucket>(), null))
            .ReturnsAsync(new List<CommonOssObjectInfo>
            {
                new CommonOssObjectInfo
                {
                    ObjectPath = "mistakes/img1.jpg",
                    Size = 1024,
                    LastModified = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero),
                    IsZombie = false,
                },
                new CommonOssObjectInfo
                {
                    ObjectPath = "mistakes/img2.jpg",
                    Size = 2048,
                    LastModified = null,
                    IsZombie = true,
                },
            });

        var service = CreateService(mockOss.Object);
        var request = new ListOssObjectsRequest { Bucket = ProtoOssBucket.Mistakes };

        var response = await service.ListOssObjects(request, CreateContext());

        Assert.Equal(2, response.Objects.Count);
        Assert.Equal("mistakes/img1.jpg", response.Objects[0].ObjectPath);
        Assert.Equal(1024, response.Objects[0].Size);
        Assert.False(response.Objects[0].IsZombie);
        Assert.Equal("mistakes/img2.jpg", response.Objects[1].ObjectPath);
        Assert.Equal(0, response.Objects[1].LastModified);
        Assert.True(response.Objects[1].IsZombie);

        mockOss.Verify(x => x.ListObjectsWithBucketAsync(It.IsAny<CommonOssBucket>(), null), Times.Once);
    }

    [Fact]
    public async Task GetRegisteredOssPaths_ShouldReturnPaths()
    {
        var service = CreateService();
        var request = new Empty();

        var response = await service.GetRegisteredOssPaths(request, CreateContext());

        Assert.NotNull(response);
    }

    [Fact]
    public async Task DeleteOssObject_WhenPathIsEmpty_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new DeleteOssObjectRequest { ObjectPath = "" };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.DeleteOssObject(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("object_path is required", ex.Status.Detail);
    }

    [Fact]
    public async Task DeleteOssObject_WhenPathStartsWithUploads_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new DeleteOssObjectRequest { ObjectPath = "uploads/student1/img.jpg" };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.DeleteOssObject(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("Uploads", ex.Status.Detail);
    }

    [Fact]
    public async Task DeleteOssObject_WhenValidPath_ShouldDeleteAndReturnTrue()
    {
        var mockOss = new Mock<IOssService>();
        mockOss.Setup(x => x.DeleteAsync("mistakes/img1.jpg"))
            .ReturnsAsync(true);

        var service = CreateService(mockOss.Object);
        var request = new DeleteOssObjectRequest { ObjectPath = "mistakes/img1.jpg" };

        var response = await service.DeleteOssObject(request, CreateContext());

        Assert.True(response.Success);
        Assert.Equal("", response.ErrorMessage);
        mockOss.Verify(x => x.DeleteAsync("mistakes/img1.jpg"), Times.Once);
    }

    [Fact]
    public async Task MoveOssObject_WhenSourcePathEmpty_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new MoveOssObjectRequest { SourcePath = "", DestBucket = ProtoOssBucket.Mistakes };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.MoveOssObject(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("source_path is required", ex.Status.Detail);
    }

    [Fact]
    public async Task MoveOssObject_WhenDestBucketIsUploads_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new MoveOssObjectRequest { SourcePath = "uploads/img.jpg", DestBucket = ProtoOssBucket.Uploads };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.MoveOssObject(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
        Assert.Contains("dest_bucket", ex.Status.Detail);
    }

    [Fact]
    public async Task MoveOssObject_WhenCopySucceeds_ShouldReturnNewPath()
    {
        var mockOss = new Mock<IOssService>();
        mockOss.Setup(x => x.CopyObjectAsync("uploads/student1/img.jpg", "mistakes/student1/img.jpg"))
            .Returns(Task.CompletedTask);
        mockOss.Setup(x => x.DeleteAsync("uploads/student1/img.jpg"))
            .ReturnsAsync(true);

        var service = CreateService(mockOss.Object);
        var request = new MoveOssObjectRequest
        {
            SourcePath = "uploads/student1/img.jpg",
            DestBucket = ProtoOssBucket.Mistakes,
        };

        var response = await service.MoveOssObject(request, CreateContext());

        Assert.True(response.Success);
        Assert.Equal("mistakes/student1/img.jpg", response.NewPath);
        mockOss.Verify(x => x.CopyObjectAsync("uploads/student1/img.jpg", "mistakes/student1/img.jpg"), Times.Once);
        mockOss.Verify(x => x.DeleteAsync("uploads/student1/img.jpg"), Times.Once);
    }

    [Fact]
    public async Task MoveOssObject_WhenDeleteSourceReturnsFalse_ShouldThrowInternal()
    {
        var mockOss = new Mock<IOssService>();
        mockOss.Setup(x => x.CopyObjectAsync(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);
        mockOss.Setup(x => x.DeleteAsync("uploads/student1/img.jpg"))
            .ReturnsAsync(false);

        var service = CreateService(mockOss.Object);
        var request = new MoveOssObjectRequest
        {
            SourcePath = "uploads/student1/img.jpg",
            DestBucket = ProtoOssBucket.Mistakes,
        };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.MoveOssObject(request, CreateContext()));

        Assert.Equal(StatusCode.Internal, ex.StatusCode);
        Assert.Contains("delete source", ex.Status.Detail);
    }
}
