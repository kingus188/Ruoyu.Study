using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Host.Services.ImageUpload;
using Microsoft.Extensions.Options;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public class FingerprintCleanupWorkerTests : IDisposable
{
    private readonly StudentDbContext _dbContext;
    private readonly ImageUploadRecordRepository _uploadRecordRepo;
    private readonly ImageFingerprintRepository _fingerprintRepo;
    private readonly Mock<IOssService> _mockOssService;
    private readonly UnitOfWork _unitOfWork;

    public FingerprintCleanupWorkerTests()
    {
        var options = new DbContextOptionsBuilder<StudentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _dbContext = new StudentDbContext(options);
        _dbContext.Database.EnsureCreated();
        _uploadRecordRepo = new ImageUploadRecordRepository(_dbContext);
        _fingerprintRepo = new ImageFingerprintRepository(_dbContext);
        _mockOssService = new Mock<IOssService>();
        _unitOfWork = new UnitOfWork(_dbContext);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    private FingerprintCleanupWorker CreateWorker(FingerprintCleanupOptions opts)
    {
        var services = new ServiceCollection();
        services.AddScoped<IImageUploadRecordRepository>(_ => _uploadRecordRepo);
        services.AddScoped<IImageFingerprintRepository>(_ => _fingerprintRepo);
        services.AddScoped<IUnitOfWork>(_ => _unitOfWork);
        services.AddScoped<IStudentOpenSubjectRepository>(_ => Mock.Of<IStudentOpenSubjectRepository>());
        services.AddSingleton(_mockOssService.Object);
        services.Configure<FingerprintCleanupOptions>(_ => { }); // prevent IOptions resolution error
        var sp = services.BuildServiceProvider();

        var options = Options.Create(opts);
        var logger = new Mock<ILogger<FingerprintCleanupWorker>>();

        return new FingerprintCleanupWorker(sp, options, logger.Object);
    }

    private async Task<ImageUploadRecordModel> SeedRecordAsync(string studentId, List<string> paths, int status, DateTimeOffset createdAt)
    {
        var record = new ImageUploadRecordModel
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            Status = status,
            ImagePaths = paths,
            ImageRotations = new List<int>(),
            CreatedAt = createdAt,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        await _uploadRecordRepo.AddAsync(record);
        await _unitOfWork.SaveChangesAsync();
        return record;
    }

    [Fact]
    public async Task CleanupByStatusAsync_ShouldDeleteExpiredCompletedRecords()
    {
        var opts = new FingerprintCleanupOptions
        {
            IntervalHours = 1,
            CompletedRetentionDays = 30,
            FailedRetentionDays = 7,
            ReturnedRetentionDays = 30,
            StalePendingRetentionDays = 7,
            BatchSize = 100
        };
        var worker = CreateWorker(opts);

        // Create a completed record older than 30 days
        var oldRecord = await SeedRecordAsync("s1", new List<string> { "uploads/s1/old.jpg" },
            (int)UploadStatus.UnderReview,
            DateTimeOffset.UtcNow.AddDays(-35));

        // Create a completed record within retention
        var recentRecord = await SeedRecordAsync("s2", new List<string> { "uploads/s2/recent.jpg" },
            (int)UploadStatus.UnderReview,
            DateTimeOffset.UtcNow.AddDays(-10));

        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);

        await worker.InvokeCleanupForTestingAsync(CancellationToken.None);

        // Old record should be deleted
        var deleted = await _uploadRecordRepo.GetByIdAsync(oldRecord.Id);
        Assert.Null(deleted);

        // Recent record should remain
        var kept = await _uploadRecordRepo.GetByIdAsync(recentRecord.Id);
        Assert.NotNull(kept);
    }

    [Fact]
    public async Task CleanupByStatusAsync_ShouldDeleteFingerprintsAlongWithRecords()
    {
        var opts = new FingerprintCleanupOptions
        {
            IntervalHours = 1,
            CompletedRetentionDays = 30,
            BatchSize = 100
        };
        var worker = CreateWorker(opts);

        var record = await SeedRecordAsync("s1", new List<string> { "uploads/s1/img.jpg" },
            (int)UploadStatus.UnderReview,
            DateTimeOffset.UtcNow.AddDays(-35));

        await _fingerprintRepo.AddRangeAsync(new List<ImageFingerprintModel>
        {
            new ImageFingerprintModel { Id = Guid.NewGuid(), Hash = "h1", StudentId = "s1", UploadRecordId = record.Id, OssPath = "uploads/s1/img.jpg", CreatedAt = DateTimeOffset.UtcNow }
        });
        await _unitOfWork.SaveChangesAsync();

        await worker.InvokeCleanupForTestingAsync(CancellationToken.None);

        var deleted = await _uploadRecordRepo.GetByIdAsync(record.Id);
        Assert.Null(deleted);

        var fpExists = await _fingerprintRepo.ExistsByOssPathAsync("uploads/s1/img.jpg");
        Assert.False(fpExists);
    }

    [Fact]
    public async Task CleanupByStatusAsync_ShouldDeleteOssFiles()
    {
        var opts = new FingerprintCleanupOptions
        {
            IntervalHours = 1,
            CompletedRetentionDays = 30,
            BatchSize = 100
        };
        var worker = CreateWorker(opts);

        var record = await SeedRecordAsync("s1", new List<string> { "uploads/s1/delete-me.jpg" },
            (int)UploadStatus.UnderReview,
            DateTimeOffset.UtcNow.AddDays(-35));

        await worker.InvokeCleanupForTestingAsync(CancellationToken.None);

        _mockOssService.Verify(x => x.DeleteAsync("uploads/s1/delete-me.jpg"), Times.Once);
    }

    [Fact]
    public async Task CleanupByStatusAsync_ShouldNotDeleteFailedRecordsWithinRetention()
    {
        var opts = new FingerprintCleanupOptions
        {
            IntervalHours = 1,
            CompletedRetentionDays = 30,
            FailedRetentionDays = 7,
            BatchSize = 100
        };
        var worker = CreateWorker(opts);

        // Failed record within 7-day retention
        var record = await SeedRecordAsync("s1", new List<string> { "uploads/s1/failed.jpg" },
            (int)UploadStatus.Failed,
            DateTimeOffset.UtcNow.AddDays(-5));

        await worker.InvokeCleanupForTestingAsync(CancellationToken.None);

        var kept = await _uploadRecordRepo.GetByIdAsync(record.Id);
        Assert.NotNull(kept);
        Assert.Equal((int)UploadStatus.Failed, kept.Status);
    }

    [Fact]
    public async Task CleanupByStatusAsync_ShouldDeleteStalePendingRecords()
    {
        var opts = new FingerprintCleanupOptions
        {
            IntervalHours = 1,
            CompletedRetentionDays = 30,
            FailedRetentionDays = 7,
            ReturnedRetentionDays = 30,
            StalePendingRetentionDays = 7,
            BatchSize = 100
        };
        var worker = CreateWorker(opts);

        // Pending record older than 7 days (stale)
        var stalePending = await SeedRecordAsync("s1", new List<string> { "uploads/s1/stale.jpg" },
            (int)UploadStatus.Pending,
            DateTimeOffset.UtcNow.AddDays(-10));

        await worker.InvokeCleanupForTestingAsync(CancellationToken.None);

        var deleted = await _uploadRecordRepo.GetByIdAsync(stalePending.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task CleanupByStatusAsync_ShouldHandleEmptyPathsGracefully()
    {
        var opts = new FingerprintCleanupOptions
        {
            IntervalHours = 1,
            CompletedRetentionDays = 30,
            BatchSize = 100
        };
        var worker = CreateWorker(opts);

        // Record with no images
        var record = await SeedRecordAsync("s1", new List<string>(),
            (int)UploadStatus.UnderReview,
            DateTimeOffset.UtcNow.AddDays(-35));

        // Should not throw
        await worker.InvokeCleanupForTestingAsync(CancellationToken.None);

        var deleted = await _uploadRecordRepo.GetByIdAsync(record.Id);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task CleanupByStatusAsync_ShouldContinueWhenOssDeleteFails()
    {
        var opts = new FingerprintCleanupOptions
        {
            IntervalHours = 1,
            CompletedRetentionDays = 30,
            BatchSize = 100
        };
        var worker = CreateWorker(opts);

        var record1 = await SeedRecordAsync("s1", new List<string> { "uploads/s1/fail.jpg" },
            (int)UploadStatus.UnderReview, DateTimeOffset.UtcNow.AddDays(-35));
        var record2 = await SeedRecordAsync("s2", new List<string> { "uploads/s2/ok.jpg" },
            (int)UploadStatus.UnderReview, DateTimeOffset.UtcNow.AddDays(-40));

        _mockOssService.Setup(x => x.DeleteAsync("uploads/s1/fail.jpg")).ThrowsAsync(new Exception("OSS down"));
        _mockOssService.Setup(x => x.DeleteAsync("uploads/s2/ok.jpg")).ReturnsAsync(true);

        await worker.InvokeCleanupForTestingAsync(CancellationToken.None);

        // Both records should be deleted from DB even if OSS delete failed
        Assert.Null(await _uploadRecordRepo.GetByIdAsync(record1.Id));
        Assert.Null(await _uploadRecordRepo.GetByIdAsync(record2.Id));
    }
}

// Expose private method for testing via reflection-free public method
public static class FingerprintCleanupWorkerTestExtensions
{
    public static async Task InvokeCleanupForTestingAsync(this FingerprintCleanupWorker worker, CancellationToken ct)
    {
        // Use reflection to invoke the private CleanupAsync method
        var method = typeof(FingerprintCleanupWorker).GetMethod("CleanupAsync",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (method != null)
        {
            await (Task)method.Invoke(worker, new object[] { ct })!;
        }
    }
}
