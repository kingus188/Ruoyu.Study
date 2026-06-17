using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;
using DomainUploadStatus = Ruoyu.Study.Student.Domain.Services.UploadStatus;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// 上传记录状态机 UT：覆盖合法转换、非法转换、Returned 状态流转、UnderReview 锁定逻辑。
/// 状态枚举：Pending=1, Processing=2, UnderReview=3, Failed=4, Returned=5
/// </summary>
public class UploadRecordStateTests : IDisposable
{
    private readonly StudentDbContext _dbContext;
    private readonly ImageUploadRecordRepository _uploadRecordRepo;
    private readonly ImageFingerprintRepository _fingerprintRepo;
    private readonly UnitOfWork _unitOfWork;
    private readonly Mock<IOssService> _ossServiceMock;
    private readonly ImageUploadDomainService _domainService;

    public UploadRecordStateTests()
    {
        var options = new DbContextOptionsBuilder<StudentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _dbContext = new StudentDbContext(options);
        _dbContext.Database.EnsureCreated();

        _uploadRecordRepo = new ImageUploadRecordRepository(_dbContext);
        _fingerprintRepo = new ImageFingerprintRepository(_dbContext);
        _unitOfWork = new UnitOfWork(_dbContext);
        _ossServiceMock = new Mock<IOssService>();

        _domainService = new ImageUploadDomainService(
            _uploadRecordRepo,
            _fingerprintRepo,
            _unitOfWork,
            _ossServiceMock.Object,
            Mock.Of<IUploadAnalysisQueue>(),
            Options.Create(new VlAnalyzerOptions()),
            Mock.Of<ILogger<ImageUploadDomainService>>());
    }

    public void Dispose() => _dbContext.Dispose();

    private async Task<ImageUploadRecordModel> SeedRecordAsync(
        string studentId = "student-1",
        List<string>? paths = null,
        DomainUploadStatus status = DomainUploadStatus.Pending)
    {
        var record = new ImageUploadRecordModel
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            Status = (int)status,
            ImagePaths = paths ?? new List<string> { "uploads/test/img1.jpg", "uploads/test/img2.jpg" },
            ImageRotations = new List<int>(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        await _uploadRecordRepo.AddAsync(record);
        await _unitOfWork.SaveChangesAsync();
        return record;
    }

    // ============================================================
    // Pending → Uploaded(UnderReview) → Completed 合法转换
    // ============================================================

    [Fact]
    public async Task Pending_To_UnderReview_ShouldSucceed()
    {
        // Pending → UnderReview（模拟 MarkUploadRecordUnderReviewAsync）
        var record = await SeedRecordAsync(status: DomainUploadStatus.Pending);

        var result = await _domainService.MarkUploadRecordUnderReviewAsync(record.Id, "student-1");

        Assert.True(result);
        var updated = await _uploadRecordRepo.GetByIdAndStudentIdAsync(record.Id, "student-1");
        Assert.NotNull(updated);
        Assert.Equal((int)DomainUploadStatus.UnderReview, updated.Status);
    }

    [Fact]
    public async Task UnderReview_To_Pending_ShouldSucceedViaReset()
    {
        // UnderReview → Pending（通过 ResetUploadRecordStatusAsync）
        var record = await SeedRecordAsync(status: DomainUploadStatus.UnderReview);

        var result = await _domainService.ResetUploadRecordStatusAsync(record.Id, "student-1", DomainUploadStatus.Pending);

        Assert.True(result);
        var updated = await _uploadRecordRepo.GetByIdAndStudentIdAsync(record.Id, "student-1");
        Assert.NotNull(updated);
        Assert.Equal((int)DomainUploadStatus.Pending, updated.Status);
    }

    [Fact]
    public async Task Failed_To_Pending_ShouldSucceedViaReset()
    {
        // Failed → Pending（重试场景）
        var record = await SeedRecordAsync(status: DomainUploadStatus.Failed);

        var result = await _domainService.ResetUploadRecordStatusAsync(record.Id, "student-1", DomainUploadStatus.Pending);

        Assert.True(result);
        var updated = await _uploadRecordRepo.GetByIdAndStudentIdAsync(record.Id, "student-1");
        Assert.NotNull(updated);
        Assert.Equal((int)DomainUploadStatus.Pending, updated.Status);
    }

    // ============================================================
    // 非法转换：Processing/UnderReview 状态下不能删除记录
    // ============================================================

    [Fact]
    public async Task Delete_ProcessingRecord_ShouldFail()
    {
        var record = await SeedRecordAsync(status: DomainUploadStatus.Processing);

        var result = await _domainService.DeleteUploadRecordAsync(record.Id, "student-1");

        Assert.False(result);
        var stillExists = await _uploadRecordRepo.GetByIdAndStudentIdAsync(record.Id, "student-1");
        Assert.NotNull(stillExists);
    }

    [Fact]
    public async Task Delete_UnderReviewRecord_ShouldFail()
    {
        var record = await SeedRecordAsync(status: DomainUploadStatus.UnderReview);

        var result = await _domainService.DeleteUploadRecordAsync(record.Id, "student-1");

        Assert.False(result);
        var stillExists = await _uploadRecordRepo.GetByIdAndStudentIdAsync(record.Id, "student-1");
        Assert.NotNull(stillExists);
    }

    [Fact]
    public async Task Delete_PendingRecord_ShouldSucceed()
    {
        _ossServiceMock
            .Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        var record = await SeedRecordAsync(status: DomainUploadStatus.Pending);

        var result = await _domainService.DeleteUploadRecordAsync(record.Id, "student-1");

        Assert.True(result);
        var deleted = await _uploadRecordRepo.GetByIdAndStudentIdAsync(record.Id, "student-1");
        Assert.Null(deleted);
    }

    [Fact]
    public async Task Delete_FailedRecord_ShouldSucceed()
    {
        _ossServiceMock
            .Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        var record = await SeedRecordAsync(status: DomainUploadStatus.Failed);

        var result = await _domainService.DeleteUploadRecordAsync(record.Id, "student-1");

        Assert.True(result);
    }

    // ============================================================
    // Returned 状态流转
    // ============================================================

    [Fact]
    public async Task MarkAsReturned_PendingRecord_ShouldSucceed()
    {
        var record = await SeedRecordAsync(status: DomainUploadStatus.Pending);

        var result = await _domainService.MarkUploadRecordAsReturnedAsync(record.Id, "student-1", "退回原因");

        Assert.True(result);
        var updated = await _uploadRecordRepo.GetByIdAndStudentIdAsync(record.Id, "student-1");
        Assert.NotNull(updated);
        Assert.Equal((int)DomainUploadStatus.Returned, updated.Status);
        Assert.Equal("退回原因", updated.Comments);
    }

    [Fact]
    public async Task MarkAsReturned_FailedRecord_ShouldSucceed()
    {
        var record = await SeedRecordAsync(status: DomainUploadStatus.Failed);

        var result = await _domainService.MarkUploadRecordAsReturnedAsync(record.Id, "student-1", "退回");

        Assert.True(result);
        var updated = await _uploadRecordRepo.GetByIdAndStudentIdAsync(record.Id, "student-1");
        Assert.NotNull(updated);
        Assert.Equal((int)DomainUploadStatus.Returned, updated.Status);
    }

    [Fact]
    public async Task MarkAsReturned_ProcessingRecord_ShouldFail()
    {
        var record = await SeedRecordAsync(status: DomainUploadStatus.Processing);

        var result = await _domainService.MarkUploadRecordAsReturnedAsync(record.Id, "student-1", "退回");

        Assert.False(result);
        var unchanged = await _uploadRecordRepo.GetByIdAndStudentIdAsync(record.Id, "student-1");
        Assert.NotNull(unchanged);
        Assert.Equal((int)DomainUploadStatus.Processing, unchanged.Status);
    }

    [Fact]
    public async Task MarkAsReturned_UnderReviewRecord_ShouldSucceed()
    {
        // Per design doc (MarkUploadRecordAsReturned/03-DESIGN.md L34, L43),
        // only Processing state should be rejected. UnderReview records CAN be
        // marked as Returned (e.g., after teacher rejection or all items reviewed).
        var record = await SeedRecordAsync(status: DomainUploadStatus.UnderReview);

        var result = await _domainService.MarkUploadRecordAsReturnedAsync(record.Id, "student-1", "退回");

        Assert.True(result);
        var updated = await _uploadRecordRepo.GetByIdAndStudentIdAsync(record.Id, "student-1");
        Assert.NotNull(updated);
        Assert.Equal((int)DomainUploadStatus.Returned, updated.Status);
    }

    [Fact]
    public async Task MarkAsReturned_ReturnedRecord_ShouldBeIdempotent()
    {
        // 已经是 Returned 状态，再次标记为 Returned 是幂等操作，返回 true
        var record = await SeedRecordAsync(status: DomainUploadStatus.Returned);

        var result = await _domainService.MarkUploadRecordAsReturnedAsync(record.Id, "student-1", "再次退回");

        Assert.True(result);
    }

    // ============================================================
    // UnderReview 状态下的锁定逻辑
    // ============================================================

    [Fact]
    public async Task RemoveImageFromRecord_UnderReviewRecord_ShouldFail()
    {
        var record = await SeedRecordAsync(
            status: DomainUploadStatus.UnderReview,
            paths: new List<string> { "uploads/test/img1.jpg", "uploads/test/img2.jpg" });

        var result = await _domainService.RemoveImageFromRecordAsync(record.Id, "student-1", 0);

        Assert.False(result.Success);
        Assert.Contains("处理中", result.Message);
    }

    [Fact]
    public async Task RemoveImagesFromRecord_UnderReviewRecord_ShouldSucceed()
    {
        // Per design doc (RemoveImagesFromRecord/02-SPEC.md FR-07, 03-DESIGN.md L32, L46),
        // only Processing state should be rejected. UnderReview records CAN have images removed
        // (e.g., after teacher confirms a mistake item, mistake service calls RemoveImagesFromRecord).
        _ossServiceMock
            .Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        var record = await SeedRecordAsync(
            status: DomainUploadStatus.UnderReview,
            paths: new List<string> { "uploads/test/img1.jpg", "uploads/test/img2.jpg" });

        var result = await _domainService.RemoveImagesFromRecordAsync(
            record.Id, "student-1", new List<string> { "uploads/test/img1.jpg" });

        Assert.True(result.Success);
        Assert.False(result.RecordDeleted);
        Assert.Equal(1, result.RemainingImageCount);
    }

    [Fact]
    public async Task RemoveImageFromRecord_ProcessingRecord_ShouldFail()
    {
        var record = await SeedRecordAsync(
            status: DomainUploadStatus.Processing,
            paths: new List<string> { "uploads/test/img1.jpg", "uploads/test/img2.jpg" });

        var result = await _domainService.RemoveImageFromRecordAsync(record.Id, "student-1", 0);

        Assert.False(result.Success);
        Assert.Contains("处理中", result.Message);
    }

    [Fact]
    public async Task RemoveImageFromRecord_PendingRecord_ShouldSucceed()
    {
        _ossServiceMock
            .Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        var record = await SeedRecordAsync(
            status: DomainUploadStatus.Pending,
            paths: new List<string> { "uploads/test/img1.jpg", "uploads/test/img2.jpg" });

        var result = await _domainService.RemoveImageFromRecordAsync(record.Id, "student-1", 0);

        Assert.True(result.Success);
        Assert.Equal(1, result.RemainingImageCount);
        Assert.False(result.RecordDeleted);
    }

    [Fact]
    public async Task RemoveImageFromRecord_PendingRecord_LastImage_ShouldDeleteRecord()
    {
        _ossServiceMock
            .Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        var record = await SeedRecordAsync(
            status: DomainUploadStatus.Pending,
            paths: new List<string> { "uploads/test/img1.jpg" });

        var result = await _domainService.RemoveImageFromRecordAsync(record.Id, "student-1", 0);

        Assert.True(result.Success);
        Assert.True(result.RecordDeleted);
        Assert.Equal(0, result.RemainingImageCount);

        var deleted = await _uploadRecordRepo.GetByIdAndStudentIdAsync(record.Id, "student-1");
        Assert.Null(deleted);
    }

    // ============================================================
    // 管理员操作不受 UnderReview 限制
    // ============================================================

    [Fact]
    public async Task AdminDelete_ProcessingRecord_ShouldFail()
    {
        var record = await SeedRecordAsync(status: DomainUploadStatus.Processing);

        var result = await _domainService.AdminDeleteUploadRecordAsync(record.Id);

        Assert.False(result);
    }

    [Fact]
    public async Task AdminDelete_UnderReviewRecord_ShouldSucceed()
    {
        // 管理员可以删除 UnderReview 状态的记录（与普通用户不同）
        _ossServiceMock
            .Setup(x => x.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        var record = await SeedRecordAsync(status: DomainUploadStatus.UnderReview);

        var result = await _domainService.AdminDeleteUploadRecordAsync(record.Id);

        Assert.True(result);
    }

    [Fact]
    public async Task AdminResetStatus_UnderReviewToPending_ShouldSucceed()
    {
        var record = await SeedRecordAsync(status: DomainUploadStatus.UnderReview);

        var result = await _domainService.AdminResetUploadRecordStatusAsync(record.Id, DomainUploadStatus.Pending);

        Assert.True(result);
        var updated = await _uploadRecordRepo.GetByIdAsync(record.Id);
        Assert.NotNull(updated);
        Assert.Equal((int)DomainUploadStatus.Pending, updated.Status);
    }

    // ============================================================
    // DeleteUploadRecordAfterReview 逻辑
    // ============================================================

    [Fact]
    public async Task DeleteAfterReview_RecordWithNoImages_ShouldDelete()
    {
        var record = await SeedRecordAsync(
            status: DomainUploadStatus.UnderReview,
            paths: new List<string>());

        var result = await _domainService.DeleteUploadRecordAfterReviewAsync(record.Id, "student-1");

        Assert.True(result);
        var deleted = await _uploadRecordRepo.GetByIdAndStudentIdAsync(record.Id, "student-1");
        Assert.Null(deleted);
    }

    [Fact]
    public async Task DeleteAfterReview_RecordWithImages_ShouldNotDelete()
    {
        var record = await SeedRecordAsync(
            status: DomainUploadStatus.UnderReview,
            paths: new List<string> { "uploads/test/img1.jpg" });

        var result = await _domainService.DeleteUploadRecordAfterReviewAsync(record.Id, "student-1");

        Assert.False(result);
        var stillExists = await _uploadRecordRepo.GetByIdAndStudentIdAsync(record.Id, "student-1");
        Assert.NotNull(stillExists);
    }

    [Fact]
    public async Task DeleteAfterReview_NonExistentRecord_ShouldReturnTrue()
    {
        // 不存在的记录视为已删除
        var result = await _domainService.DeleteUploadRecordAfterReviewAsync(Guid.NewGuid(), "student-1");

        Assert.True(result);
    }
}
