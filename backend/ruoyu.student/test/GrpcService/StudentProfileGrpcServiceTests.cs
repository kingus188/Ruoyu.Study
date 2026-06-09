using System;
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

namespace Ruoyu.Study.Student.Domain.Tests;

public class StudentProfileGrpcServiceTests : IDisposable
{
    private readonly TestDbContextHelper _dbHelper;
    private readonly StudentProfileRepository _profileRepo;
    private readonly StudentUserMappingRepository _mappingRepo;
    private readonly UnitOfWork _unitOfWork;

    public StudentProfileGrpcServiceTests()
    {
        _dbHelper = new TestDbContextHelper();
        _profileRepo = new StudentProfileRepository(_dbHelper.Context);
        _mappingRepo = new StudentUserMappingRepository(_dbHelper.Context);
        _unitOfWork = new UnitOfWork(_dbHelper.Context);
    }

    public void Dispose() => _dbHelper.Dispose();

    private ServerCallContext CreateContext()
    {
        return TestServerCallContextImpl.Create(
            requestHeaders: new Metadata(),
            cancellationToken: CancellationToken.None);
    }

    private StudentManagementGrpcServiceImpl CreateService()
    {
        var mockOpenSubjectRepo = Mock.Of<IStudentOpenSubjectRepository>();
        var mockUploadRecordRepo = Mock.Of<IImageUploadRecordRepository>();
        var mockFingerprintRepo = Mock.Of<IImageFingerprintRepository>();

        return new StudentManagementGrpcServiceImpl(
            new StudentProfileDomainService(_profileRepo, _mappingRepo, _unitOfWork),
            new StudentUserMappingDomainService(_mappingRepo, _profileRepo, _unitOfWork),
            new StudentOpenSubjectDomainService(mockOpenSubjectRepo),
            mockUploadRecordRepo,
            mockFingerprintRepo,
            Mock.Of<IOssService>(),
            _unitOfWork,
            Mock.Of<IUploadAnalyzer>(),
            Mock.Of<ILogger<StudentManagementGrpcServiceImpl>>());
    }

    [Fact]
    public async Task CreateStudent_WhenNameExceeds100Chars_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var longName = new string('A', 101);
        var request = new CreateStudentRequest
        {
            Name = longName,
            Grade = Grade.Middle1,
        };
        request.IdentityAccountIds.Add(Guid.NewGuid().ToString());

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.CreateStudent(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task CreateStudent_WhenNameIsEmpty_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new CreateStudentRequest
        {
            Name = "",
            Grade = Grade.Middle1,
        };
        request.IdentityAccountIds.Add(Guid.NewGuid().ToString());

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.CreateStudent(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task UpdateStudent_WhenNameExceeds100Chars_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var longName = new string('A', 101);
        var request = new UpdateStudentRequest
        {
            StudentId = Guid.NewGuid().ToString(),
            Name = longName,
            Grade = Grade.Middle1,
        };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.UpdateStudent(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task GetStudent_WhenInvalidStudentId_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new GetStudentRequest { StudentId = "not-a-guid" };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.GetStudent(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }

    [Fact]
    public async Task DeleteStudent_WhenInvalidStudentId_ShouldThrowInvalidArgument()
    {
        var service = CreateService();
        var request = new DeleteStudentRequest { StudentId = "not-a-guid" };

        var ex = await Assert.ThrowsAsync<RpcException>(() =>
            service.DeleteStudent(request, CreateContext()));

        Assert.Equal(StatusCode.InvalidArgument, ex.StatusCode);
    }
}
