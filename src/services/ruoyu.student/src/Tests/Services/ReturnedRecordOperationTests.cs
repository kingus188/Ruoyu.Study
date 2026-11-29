using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;
using Ruoyu.Study.Student.Database.Entities;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKJEY4 acceptance tests for the CreateReturnedRecord idempotency
/// protocol: same operationId + same payload replays the stored record
/// without new products, a different payload is a conflict with no side
/// effects, the legacy no-operationId path keeps its baseline behavior,
/// and the read-back query exposes the operation's terminal state.
/// IKJFES adds the fingerprint hash failure contract: when any object
/// cannot be downloaded or hashed the whole creation fails with zero
/// writes and a retry with the same operationId creates real SHA-256
/// fingerprints.
/// </summary>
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

    private static List<ImagePathEntry> Entries(params string[] paths) =>
        paths.Select(p => new ImagePathEntry { Path = p, Type = "mistake" }).ToList();

    [Fact]
    public async Task SameOperationIdAndPayload_ReplaysExistingRecordWithoutNewProducts()
    {
        _mockOssService.Setup(x => x.DownloadAsync(It.IsAny<string>()))
            .ReturnsAsync(new MemoryStream(new byte[] { 1, 2, 3 }));

        var first = await _service.CreateReturnedRecordAsync(
            "student-1", Entries("uploads/old/a.jpg"), "重新上传", "图片模糊", "op-return-1");
        var second = await _service.CreateReturnedRecordAsync(
            "student-1", Entries("uploads/old/a.jpg"), "重新上传", "图片模糊", "op-return-1");

        Assert.Equal(ReturnedRecordOperationOutcome.Created, first.Outcome);
        Assert.Equal(ReturnedRecordOperationOutcome.Replayed, second.Outcome);
        Assert.NotNull(first.Record);
        Assert.NotNull(second.Record);
        Assert.Equal(first.Record!.Id, second.Record!.Id);

        // Exactly one returned record and one fingerprint row were produced.
        await _unitOfWork.SaveChangesAsync();
        var records = await _dbContext.ImageUploadRecords.ToListAsync();
        var fingerprints = await _dbContext.Set<ImageFingerprintEntity>().ToListAsync();
        Assert.Single(records);
        Assert.Single(fingerprints);
    }

    [Fact]
    public async Task SameOperationIdDifferentPayload_ReturnsConflictWithNoSideEffects()
    {
        _mockOssService.Setup(x => x.DownloadAsync(It.IsAny<string>()))
            .ReturnsAsync(new MemoryStream(new byte[] { 1, 2, 3 }));

        var first = await _service.CreateReturnedRecordAsync(
            "student-1", Entries("uploads/old/a.jpg"), "重新上传", "图片模糊", "op-return-2");
        var conflict = await _service.CreateReturnedRecordAsync(
            "student-1", Entries("uploads/old/b.jpg"), "重新上传", "图片模糊", "op-return-2");

        Assert.Equal(ReturnedRecordOperationOutcome.Created, first.Outcome);
        Assert.Equal(ReturnedRecordOperationOutcome.Conflict, conflict.Outcome);
        Assert.NotNull(conflict.ErrorMessage);

        // Different comments / returnReason / entry order also count as a
        // different payload for the same operationId.
        var reorderedEntries = Entries("uploads/old/a.jpg");
        reorderedEntries.Add(new ImagePathEntry { Path = "uploads/old/extra.jpg", Type = "homework" });
        var conflictByPayload = await _service.CreateReturnedRecordAsync(
            "student-1", reorderedEntries, "其他备注", "图片模糊", "op-return-2");
        Assert.Equal(ReturnedRecordOperationOutcome.Conflict, conflictByPayload.Outcome);

        // The conflicting attempts created nothing new.
        await _unitOfWork.SaveChangesAsync();
        Assert.Single(await _dbContext.ImageUploadRecords.ToListAsync());
        Assert.Single(await _dbContext.Set<ImageFingerprintEntity>().ToListAsync());
    }

    [Fact]
    public async Task WithoutOperationId_KeepsLegacyBehaviorAndWritesNoOperationRow()
    {
        // A fresh stream per call: the shared-instance setup previously
        // returned a disposed MemoryStream on the second call, and the Guid
        // hash fallback silently masked it (the exact defect IKJFES removes).
        _mockOssService.Setup(x => x.DownloadAsync(It.IsAny<string>()))
            .ReturnsAsync((string _) => new MemoryStream(new byte[] { 1, 2, 3 }));

        var first = await _service.CreateReturnedRecordAsync(
            "student-1", Entries("uploads/old/a.jpg"), "重新上传", "图片模糊");
        var second = await _service.CreateReturnedRecordAsync(
            "student-1", Entries("uploads/old/a.jpg"), "重新上传", "图片模糊");

        // Legacy callers keep the pre-protocol behavior: every call creates a
        // fresh record and no idempotency row is persisted.
        Assert.Equal(ReturnedRecordOperationOutcome.Created, first.Outcome);
        Assert.Equal(ReturnedRecordOperationOutcome.Created, second.Outcome);
        Assert.NotEqual(first.Record!.Id, second.Record!.Id);

        await _unitOfWork.SaveChangesAsync();
        Assert.Equal(2, (await _dbContext.ImageUploadRecords.ToListAsync()).Count);
        Assert.Empty(await _dbContext.ReturnedRecordOperations.ToListAsync());

        // Both creations stored real SHA-256 hex fingerprints.
        var fingerprints = await _dbContext.Set<ImageFingerprintEntity>().ToListAsync();
        Assert.Equal(2, fingerprints.Count);
        foreach (var fingerprint in fingerprints)
        {
            Assert.Matches("^[0-9a-f]{64}$", fingerprint.Hash);
        }
    }

    [Fact]
    public async Task ReadBack_ReturnsTerminalSummaryAfterCreateAndNullWhenUnknown()
    {
        _mockOssService.Setup(x => x.DownloadAsync(It.IsAny<string>()))
            .ReturnsAsync(new MemoryStream(new byte[] { 1, 2, 3 }));

        Assert.Null(await _service.GetReturnedRecordOperationAsync("op-never-seen"));

        var created = await _service.CreateReturnedRecordAsync(
            "student-1", Entries("uploads/old/a.jpg"), "重新上传", "图片模糊", "op-return-3");

        var summary = await _service.GetReturnedRecordOperationAsync("op-return-3");
        Assert.NotNull(summary);
        Assert.Equal("op-return-3", summary!.OperationId);
        Assert.Equal("student-1", summary.StudentId);
        Assert.Equal(created.Record!.Id, summary.UploadRecordId);
        Assert.NotNull(summary.Record);
        Assert.Equal((int)UploadStatus.Returned, summary.Record!.Status);

        // After the record is deleted by a later business flow the operation
        // row remains the terminal answer with a null record summary.
        await _imageUploadRecordRepository.DeleteAsync(created.Record.Id);
        await _unitOfWork.SaveChangesAsync();
        var afterDelete = await _service.GetReturnedRecordOperationAsync("op-return-3");
        Assert.NotNull(afterDelete);
        Assert.Null(afterDelete!.Record);

        // A replay after the record is gone is a deterministic failure, not a
        // second creation.
        var replay = await _service.CreateReturnedRecordAsync(
            "student-1", Entries("uploads/old/a.jpg"), "重新上传", "图片模糊", "op-return-3");
        Assert.Equal(ReturnedRecordOperationOutcome.Failed, replay.Outcome);
        await _unitOfWork.SaveChangesAsync();
        Assert.Empty(await _dbContext.ImageUploadRecords.ToListAsync());
    }

    [Fact]
    public async Task ObjectDownloadOrHashFailure_FailsWithZeroWritesAcrossAllThreeTables()
    {
        _mockOssService.Setup(x => x.DownloadAsync(It.IsAny<string>()))
            .ThrowsAsync(new IOException("oss object unavailable"));

        var result = await _service.CreateReturnedRecordAsync(
            "student-1", Entries("uploads/old/a.jpg", "uploads/old/b.jpg"), "重新上传", "图片模糊", "op-return-4");

        Assert.Equal(ReturnedRecordOperationOutcome.Failed, result.Outcome);
        Assert.NotNull(result.ErrorMessage);
        Assert.Null(result.Record);

        // The failure log names the failing object path and states the
        // zero-write, same-operationId retry semantics.
        _mockImageUploadLogger.Verify(
            x => x.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) =>
                    state.ToString()!.Contains("uploads/old/a.jpg")
                    && state.ToString()!.Contains("nothing was written")
                    && state.ToString()!.Contains("retried")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);

        // No partial writes anywhere: record, fingerprint and operation rows.
        await _unitOfWork.SaveChangesAsync();
        Assert.Empty(await _dbContext.ImageUploadRecords.ToListAsync());
        Assert.Empty(await _dbContext.Set<ImageFingerprintEntity>().ToListAsync());
        Assert.Empty(await _dbContext.ReturnedRecordOperations.ToListAsync());

        // The read-back cannot find the operation either: it was never created.
        Assert.Null(await _service.GetReturnedRecordOperationAsync("op-return-4"));
    }

    [Fact]
    public async Task RetryWithSameOperationIdAfterHashFailure_CreatesRecordWithRealSha256Hashes()
    {
        _mockOssService.SetupSequence(x => x.DownloadAsync(It.IsAny<string>()))
            .ThrowsAsync(new IOException("oss object temporarily unavailable"))
            .ReturnsAsync(new MemoryStream(new byte[] { 1, 2, 3 }))
            .ReturnsAsync(new MemoryStream(new byte[] { 4, 5, 6 }));

        var failed = await _service.CreateReturnedRecordAsync(
            "student-1", Entries("uploads/old/a.jpg", "uploads/old/b.jpg"), "重新上传", "图片模糊", "op-return-5");
        var retried = await _service.CreateReturnedRecordAsync(
            "student-1", Entries("uploads/old/a.jpg", "uploads/old/b.jpg"), "重新上传", "图片模糊", "op-return-5");

        Assert.Equal(ReturnedRecordOperationOutcome.Failed, failed.Outcome);
        Assert.Equal(ReturnedRecordOperationOutcome.Created, retried.Outcome);

        await _unitOfWork.SaveChangesAsync();
        var fingerprints = await _dbContext.Set<ImageFingerprintEntity>().ToListAsync();
        Assert.Equal(2, fingerprints.Count);

        // Every stored hash is a real 64-character lowercase hex SHA-256,
        // never a synthetic 36-character Guid.
        foreach (var fingerprint in fingerprints)
        {
            Assert.Matches(new Regex("^[0-9a-f]{64}$"), fingerprint.Hash);
        }

        Assert.Single(await _dbContext.ImageUploadRecords.ToListAsync());
        Assert.Single(await _dbContext.ReturnedRecordOperations.ToListAsync());
    }
}
