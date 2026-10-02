using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Moq;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKJEY6 acceptance tests for the RemoveProcessedImages three-state
/// protocol: a completed removal is replay-answerable from its tombstone
/// (idempotent success, single tombstone row), an unknown record fails with
/// an explicit classification, and partial removals keep their existing
/// idempotent no-op behavior without writing a tombstone.
/// </summary>
public class RemovalTombstoneTests : TestBase
{
    private readonly ImageUploadDomainService _service;

    public RemovalTombstoneTests()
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

    private async Task<ImageUploadRecordModel> SeedRecordAsync(int imageCount)
    {
        var record = new ImageUploadRecordModel
        {
            Id = Guid.NewGuid(),
            StudentId = "student-tomb",
            Status = (int)UploadStatus.Pending,
            ImagePaths = Enumerable.Range(0, imageCount)
                .Select(i => new ImagePathEntry { Path = $"uploads/tomb/{i}.jpg", Type = "mistake" })
                .ToList(),
            CreatedAt = DateTimeOffset.UtcNow
        };
        await _imageUploadRecordRepository.AddAsync(record);
        await _unitOfWork.SaveChangesAsync();
        return record;
    }

    private async Task<int> TombstoneCountAsync() =>
        await _dbContext.UploadRecordRemovalTombstones.CountAsync();

    [Fact]
    public async Task FullRemoval_WritesTombstone_AndReplayReturnsIdempotentSuccess()
    {
        _mockOssService.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);
        var record = await SeedRecordAsync(2);
        var allPaths = record.ImagePaths.Select(p => p.Path).ToList();

        var removal = await _service.RemoveProcessedImagesAsync(record.Id, allPaths);

        Assert.True(removal.Success);
        Assert.True(removal.RecordDeleted);
        Assert.Equal(0, removal.RemainingImageCount);
        Assert.Equal(RemoveProcessedImagesErrorKind.None, removal.ErrorKind);
        Assert.Equal(1, await TombstoneCountAsync());
        var tombstone = await _removalTombstoneRepository.GetByRecordIdAsync(record.Id);
        Assert.NotNull(tombstone);
        Assert.Equal(2, tombstone!.RemovedImageCount);

        // Replay after the response was lost: idempotent success answered
        // from the tombstone, no second tombstone, no resurrected record.
        var replay = await _service.RemoveProcessedImagesAsync(record.Id, allPaths);
        Assert.True(replay.Success);
        Assert.True(replay.RecordDeleted);
        Assert.Equal(0, replay.RemainingImageCount);
        Assert.Equal(RemoveProcessedImagesErrorKind.None, replay.ErrorKind);
        Assert.Equal(1, await TombstoneCountAsync());
        Assert.Null(await _imageUploadRecordRepository.GetByIdAsync(record.Id));
    }

    [Fact]
    public async Task UnknownRecord_WithoutTombstone_FailsWithUnknownRecordKind()
    {
        var result = await _service.RemoveProcessedImagesAsync(
            Guid.NewGuid(), new List<string> { "uploads/tomb/missing.jpg" });

        Assert.False(result.Success);
        Assert.False(result.RecordDeleted);
        Assert.Equal(RemoveProcessedImagesErrorKind.UnknownRecord, result.ErrorKind);
        Assert.Equal(0, await TombstoneCountAsync());
    }

    [Fact]
    public async Task PartialRemoval_ReplaySameRequestIsNoOpWithoutTombstone()
    {
        var record = await SeedRecordAsync(3);
        var firstTwo = record.ImagePaths.Take(2).Select(p => p.Path).ToList();

        var removal = await _service.RemoveProcessedImagesAsync(record.Id, firstTwo);
        Assert.True(removal.Success);
        Assert.False(removal.RecordDeleted);
        Assert.Equal(1, removal.RemainingImageCount);
        Assert.Equal(0, await TombstoneCountAsync());

        // Replaying the same request after the paths are already removed is
        // an idempotent no-op: nothing changes and no tombstone appears.
        var replay = await _service.RemoveProcessedImagesAsync(record.Id, firstTwo);
        Assert.True(replay.Success);
        Assert.False(replay.RecordDeleted);
        Assert.Equal(1, replay.RemainingImageCount);
        Assert.Equal(0, await TombstoneCountAsync());

        var persisted = await _imageUploadRecordRepository.GetByIdAsync(record.Id);
        Assert.NotNull(persisted);
        Assert.Single(persisted!.ImagePaths);
    }

    [Fact]
    public async Task Tombstone_OnlyWrittenWhenLastPathsRemoved()
    {
        var record = await SeedRecordAsync(2);
        var first = record.ImagePaths[0].Path;
        var last = record.ImagePaths[1].Path;

        await _service.RemoveProcessedImagesAsync(record.Id, new List<string> { first });
        Assert.Equal(0, await TombstoneCountAsync());

        // Removing the last path deletes the record; the tombstone records
        // the image count of the record at deletion time (the final slice).
        await _service.RemoveProcessedImagesAsync(record.Id, new List<string> { last });
        Assert.Equal(1, await TombstoneCountAsync());
        var tombstone = await _removalTombstoneRepository.GetByRecordIdAsync(record.Id);
        Assert.Equal(1, tombstone!.RemovedImageCount);
    }
}
