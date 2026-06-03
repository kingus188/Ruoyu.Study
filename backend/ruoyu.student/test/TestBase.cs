using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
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
    protected Mock<IUploadDispatcher> _mockUploadDispatcher;
    protected IOptions<VlAnalyzerOptions> _vlOptions;

    public TestBase()
    {
        var options = new DbContextOptionsBuilder<StudentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _dbContext = new StudentDbContext(options);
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
        _mockUploadDispatcher = new Mock<IUploadDispatcher>();
        _vlOptions = Options.Create(new VlAnalyzerOptions { ApiKey = "test-api-key" });
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }
}
