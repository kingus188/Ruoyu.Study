using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public class ReturnedRecordOperationTests : TestBase
{
    private readonly ImageUploadDomainService _service;

    public ReturnedRecordOperationTests()
    {
        _service = new ImageUploadDomainService(
            _imageUploadRecordRepository,
            _imageFingerprintRepository,
            _removalTombstoneRepository,
            _returnedRecordOperationRepository,
            _unitOfWork,
            _mockOssService.Object,
            _uploadAnalysisQueue,
            _mockImageUploadLogger.Object, new global::Ruoyu.Study.Student.Domain.Tests.TestSourceObjectProtection());
    }

    [Fact]
    public async Task ReadBack_ReturnsHistoricalSummaryAndNullWhenUnknown()
    {
        Assert.Null(await _service.GetReturnedRecordOperationAsync("op-never-seen"));

        var record = new ImageUploadRecordModel { Id = Guid.NewGuid(), StudentId = "student-1", Status = (int)UploadStatus.Returned };
        await _dbContext.SeedUploadAsync(record);
        _dbContext.ReturnedRecordOperations.Add(new() { OperationId = "op-return-3", StudentId = record.StudentId,
            UploadRecordId = record.Id, PayloadDigest = new string('a', 64), CreatedAt = DateTimeOffset.UtcNow });
        await _unitOfWork.SaveChangesAsync();
        var summary = await _service.GetReturnedRecordOperationAsync("op-return-3");
        Assert.NotNull(summary);
        Assert.Equal("op-return-3", summary!.OperationId);
        Assert.Equal("student-1", summary.StudentId);
        Assert.Equal(record.Id, summary.UploadRecordId);
        Assert.NotNull(summary.Record);
        Assert.Equal((int)UploadStatus.Returned, summary.Record!.Status);

        // After the record is deleted by a later business flow the operation
        // row remains the terminal answer with a null record summary.
        await _imageUploadRecordRepository.DeleteAsync(record.Id);
        await _unitOfWork.SaveChangesAsync();
        var afterDelete = await _service.GetReturnedRecordOperationAsync("op-return-3");
        Assert.NotNull(afterDelete);
        Assert.Null(afterDelete!.Record);

        Assert.Empty(await _dbContext.ImageUploadRecords.ToListAsync());
    }
}
