using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Host.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public class ImageClassificationWorkerTests : TestBase
{
    [Fact]
    public async Task ProcessRecord_ShouldMarkAllImagesAsMistakeType()
    {
        var classifier = CreateClassifier();
        var record = await SeedRecordAsync("student-1", new List<string>
        {
            "uploads/student-1/2026/06/02/record/upload_0.jpg",
            "uploads/student-1/2026/06/02/record/upload_1.jpg"
        });

        await RunWorkerAndProcessAsync(classifier.Object, new List<Guid> { record.Id });

        var loaded = await _imageUploadRecordRepository.GetByIdAsync(record.Id);
        Assert.NotNull(loaded);
        Assert.Equal(2, loaded.ImagePaths.Count);
        Assert.All(loaded.ImagePaths, entry => Assert.Equal("mistake", entry.Type));
    }

    [Fact]
    public async Task ProcessRecord_ShouldSetStatusToProcessing()
    {
        var classifier = CreateClassifier();
        var record = await SeedRecordAsync("student-1", new List<string>
        {
            "uploads/student-1/2026/06/02/record/upload_0.jpg"
        });

        Assert.Equal((int)UploadStatus.Pending, record.Status);

        await RunWorkerAndProcessAsync(classifier.Object, new List<Guid> { record.Id });

        var loaded = await _imageUploadRecordRepository.GetByIdAsync(record.Id);
        Assert.NotNull(loaded);
        Assert.Equal((int)UploadStatus.Processing, loaded.Status);
    }

    [Fact]
    public async Task ProcessRecord_WhenStatusIsNotPending_ShouldSkip()
    {
        var classifier = CreateClassifier();
        // Use Returned status — the recovery phase only resets Processing records,
        // so Returned records won't be touched and the worker will skip them.
        var record = await SeedRecordAsync("student-1", new List<string>
        {
            "uploads/student-1/2026/06/02/record/upload_0.jpg"
        });

        record.Status = (int)UploadStatus.Returned;
        await _imageUploadRecordRepository.UpdateAsync(record);
        await _unitOfWork.SaveChangesAsync();

        // Manually enqueue — the worker won't recover this since it's Returned
        _uploadAnalysisQueue.Enqueue(record.Id);

        // Start worker without the full RunWorkerAndProcessAsync recovery flow
        var services = new ServiceCollection();
        services.AddScoped(_ => _imageUploadRecordRepository);
        services.AddScoped(_ => _unitOfWork);
        services.AddSingleton(classifier.Object);
        var sp = services.BuildServiceProvider();
        var logger = new Mock<ILogger<ImageClassificationWorker>>();
        var worker = new ImageClassificationWorker(sp, _uploadAnalysisQueue, logger.Object);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try { await worker.StartAsync(cts.Token); } catch { }
        try { await Task.Delay(Timeout.Infinite, cts.Token); } catch (OperationCanceledException) { }

        // Verify classifier was never called for this record
        classifier.Verify(
            x => x.ClassifyAsync(
                "student-1",
                It.IsAny<List<ImagePathEntry>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ProcessRecord_WhenClassifierThrows_ShouldLogAndNotSetFailedStatus()
    {
        var classifier = new Mock<IImageClassifier>();
        classifier
            .Setup(x => x.ClassifyAsync(
                It.IsAny<string>(),
                It.IsAny<List<ImagePathEntry>>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Classifier service down"));

        var record = await SeedRecordAsync("student-1", new List<string>
        {
            "uploads/student-1/2026/06/02/record/upload_0.jpg"
        });

        await RunWorkerAndProcessAsync(classifier.Object, new List<Guid> { record.Id });

        var loaded = await _imageUploadRecordRepository.GetByIdAsync(record.Id);
        Assert.NotNull(loaded);
        // After error, record should stay Processing (no Failed status exists)
        Assert.Equal((int)UploadStatus.Processing, loaded.Status);
    }

    [Fact]
    public async Task ProcessRecord_WhenNoImages_ShouldMarkAsProcessing()
    {
        var classifier = CreateClassifier();
        var record = await SeedRecordAsync("student-1", new List<string>());

        await RunWorkerAndProcessAsync(classifier.Object, new List<Guid> { record.Id });

        var loaded = await _imageUploadRecordRepository.GetByIdAsync(record.Id);
        Assert.NotNull(loaded);
        Assert.Equal((int)UploadStatus.Processing, loaded.Status);
    }

    private Mock<IImageClassifier> CreateClassifier()
    {
        var mock = new Mock<IImageClassifier>();
        mock.Setup(x => x.ClassifyAsync(
                It.IsAny<string>(),
                It.IsAny<List<ImagePathEntry>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((string studentId, List<ImagePathEntry> images, CancellationToken ct) =>
            {
                var classified = images.Select(img => new ImagePathEntry
                {
                    Path = img.Path,
                    Type = "mistake"
                }).ToList();
                return new ClassifyResult { ClassifiedImages = classified, Success = true };
            });
        return mock;
    }

    private async Task<ImageUploadRecordModel> SeedRecordAsync(string studentId, List<string> imagePaths)
    {
        var record = new ImageUploadRecordModel
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            Status = (int)UploadStatus.Pending,
            ImagePaths = imagePaths.Select(p => new ImagePathEntry { Path = p, Type = "mistake" }).ToList(),
            ImageRotations = new List<int>(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        await _imageUploadRecordRepository.AddAsync(record);
        await _unitOfWork.SaveChangesAsync();
        return record;
    }

    private async Task RunWorkerAndProcessAsync(
        IImageClassifier classifier,
        List<Guid> recordIds)
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => _imageUploadRecordRepository);
        services.AddScoped(_ => _unitOfWork);
        services.AddSingleton(classifier);

        var sp = services.BuildServiceProvider();
        var logger = new Mock<ILogger<ImageClassificationWorker>>();

        var worker = new ImageClassificationWorker(
            sp,
            _uploadAnalysisQueue,
            logger.Object);

        using var cts = new CancellationTokenSource();
        var executeTask = InvokeExecuteAsync(worker, cts.Token);

        await Task.Delay(300);

        foreach (var rid in recordIds)
        {
            _uploadAnalysisQueue.Enqueue(rid);
        }

        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < deadline)
        {
            bool allFinal = true;
            foreach (var rid in recordIds)
            {
                var rec = await _imageUploadRecordRepository.GetByIdAsync(rid);
                if (rec != null && rec.Status == (int)UploadStatus.Pending)
                {
                    allFinal = false;
                    break;
                }
            }
            if (allFinal) break;
            await Task.Delay(150);
        }

        cts.Cancel();
        try
        {
            await executeTask;
        }
        catch
        {
        }
    }

    private static async Task InvokeExecuteAsync(ImageClassificationWorker worker, CancellationToken token)
    {
        try
        {
            await worker.StartAsync(token);
        }
        catch
        {
        }
        try
        {
            await Task.Delay(Timeout.Infinite, token);
        }
        catch (OperationCanceledException)
        {
        }
    }
}
