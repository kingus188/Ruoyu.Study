using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Domain.Tests;

public class TestBase : IDisposable
{
    protected StudentDbContext _dbContext;
    protected IStudentProfileRepository _profileRepository;
    protected ICheckInRepository _checkInRepository;
    protected IStudentUserMappingRepository _mappingRepository;
    protected IImageUploadRecordRepository _imageUploadRecordRepository;
    protected IImageFingerprintRepository _imageFingerprintRepository;
    protected IUnitOfWork _unitOfWork;
    protected Mock<IOssService> _mockOssService;
    protected Mock<ILogger<ImageUploadDomainService>> _mockImageUploadLogger;
    protected IUploadAnalysisQueue _uploadAnalysisQueue;

    public TestBase()
    {
        var options = new DbContextOptionsBuilder<StudentDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        _dbContext = new StudentDbContext(options);
        _dbContext.Database.OpenConnection();
        _dbContext.Database.EnsureCreated();

        _profileRepository = new StudentProfileRepository(_dbContext);
        _checkInRepository = new CheckInRepository(_dbContext);
        _mappingRepository = new StudentUserMappingRepository(_dbContext);
        _imageUploadRecordRepository = new ImageUploadRecordRepository(_dbContext);
        _imageFingerprintRepository = new ImageFingerprintRepository(_dbContext);
        _unitOfWork = new UnitOfWork(_dbContext);
        _mockOssService = new Mock<IOssService>();
        _mockImageUploadLogger = new Mock<ILogger<ImageUploadDomainService>>();
        _uploadAnalysisQueue = new UploadAnalysisQueue();
    }

    public void Dispose()
    {
        _dbContext.Database.CloseConnection();
        _dbContext.Dispose();
    }
}
