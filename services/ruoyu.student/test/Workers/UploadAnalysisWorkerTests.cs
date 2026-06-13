using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Host.Services.VlImageAnalysis;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public class UploadAnalysisWorkerTests : TestBase
{
    [Fact]
    public async Task ProcessRecord_WhenAnalyzerSkips_ShouldMarkCompleted()
    {
        var analyzer = CreateAnalyzer(new AnalysisResult { Groups = new List<ImageGroup>(), Skipped = true });
        var dispatcher = CreateDispatcher();

        var record = await SeedRecordAsync("student-1", new List<string>
        {
            "uploads/student-1/2026/06/02/record/upload_0.jpg"
        });

        await RunWorkerAndProcessAsync(analyzer.Object, dispatcher.Object, new List<Guid> { record.Id });

        var loaded = await _imageUploadRecordRepository.GetByIdAsync(record.Id);
        Assert.NotNull(loaded);
        Assert.Equal((int)UploadStatus.UnderReview, loaded.Status);
        dispatcher.Verify(x => x.SubmitMistakeUploadAsync(
            It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<IReadOnlyList<string>>(), It.IsAny<string?>(),
            It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ProcessRecord_WhenAnalyzerReturnsGroups_ShouldCallMistakeForEachGroup()
    {
        var groups = new List<ImageGroup>
        {
            new ImageGroup { ImageIndices = new List<int> { 0, 1 }, Subject = 1, Grade = 7, Description = "语文一组" },
            new ImageGroup { ImageIndices = new List<int> { 2 }, Subject = 3, Grade = 7, Description = "英语一组" }
        };
        var analyzer = CreateAnalyzer(new AnalysisResult { Groups = groups, Skipped = false });

        var submitCalls = new List<(string StudentId, int Subject, int Grade, int ImageCount, string SourceUploadId)>();
        var dispatcher = CreateDispatcher();
        dispatcher
            .Setup(x => x.SubmitMistakeUploadAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<string?>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((string studentId, int subject, int grade, IReadOnlyList<string> imagePaths, string? comments, string sourceUploadId, CancellationToken _) =>
                new MistakeSubmitResult
                {
                    Success = true,
                    CreatedItemIds = new List<string> { Guid.NewGuid().ToString() }
                })
            .Callback<string, int, int, IReadOnlyList<string>, string?, string, CancellationToken>(
                (sid, subject, grade, paths, _, sourceUploadId, _) =>
                {
                    submitCalls.Add((sid, subject, grade, paths.Count, sourceUploadId));
                });

        var record = await SeedRecordAsync("student-1", new List<string>
        {
            "uploads/student-1/2026/06/02/record/upload_0.jpg",
            "uploads/student-1/2026/06/02/record/upload_1.jpg",
            "uploads/student-1/2026/06/02/record/upload_2.jpg"
        });

        await RunWorkerAndProcessAsync(analyzer.Object, dispatcher.Object, new List<Guid> { record.Id }, vlConfigured: true);

        Assert.Equal(2, submitCalls.Count);
        Assert.Contains(submitCalls, c => c.Subject == 1 && c.Grade == 7 && c.ImageCount == 2);
        Assert.Contains(submitCalls, c => c.Subject == 3 && c.Grade == 7 && c.ImageCount == 1);
        Assert.All(submitCalls, c => Assert.Equal(record.Id.ToString(), c.SourceUploadId));
        Assert.All(submitCalls, c => Assert.Equal("student-1", c.StudentId));
    }

    [Fact]
    public async Task ProcessRecord_WhenRecordStatusIsNotPending_ShouldSkip()
    {
        var analyzer = CreateAnalyzer(new AnalysisResult { Groups = new List<ImageGroup>(), Skipped = true });
        var dispatcher = CreateDispatcher();

        var record = await SeedRecordAsync("student-1", new List<string>
        {
            "uploads/student-1/2026/06/02/record/upload_0.jpg"
        });
        record.Status = (int)UploadStatus.UnderReview;
        await _imageUploadRecordRepository.UpdateAsync(record);
        await _unitOfWork.SaveChangesAsync();

        await RunWorkerAndProcessAsync(analyzer.Object, dispatcher.Object, new List<Guid> { record.Id });

        await Task.Delay(500);
        dispatcher.Verify(x => x.SubmitMistakeUploadAsync(
            It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<IReadOnlyList<string>>(), It.IsAny<string?>(),
            It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ProcessRecord_WhenAnalyzerThrows_ShouldMarkFailed()
    {
        var analyzer = new Mock<IUploadAnalyzer>();
        analyzer
            .Setup(x => x.AnalyzeAsync(It.IsAny<string>(), It.IsAny<List<string>>()))
            .ThrowsAsync(new InvalidOperationException("VL down"));

        var dispatcher = CreateDispatcher();

        var record = await SeedRecordAsync("student-1", new List<string>
        {
            "uploads/student-1/2026/06/02/record/upload_0.jpg"
        });

        await RunWorkerAndProcessAsync(analyzer.Object, dispatcher.Object, new List<Guid> { record.Id }, vlConfigured: true);

        var loaded = await _imageUploadRecordRepository.GetByIdAsync(record.Id);
        Assert.NotNull(loaded);
        Assert.Equal((int)UploadStatus.Failed, loaded.Status);
    }

    [Fact]
    public async Task ProcessRecord_WhenImagePathsEmpty_ShouldMarkCompleted()
    {
        var analyzer = CreateAnalyzer(new AnalysisResult { Groups = new List<ImageGroup>(), Skipped = true });
        var dispatcher = CreateDispatcher();

        var record = await SeedRecordAsync("student-1", new List<string>());

        await RunWorkerAndProcessAsync(analyzer.Object, dispatcher.Object, new List<Guid> { record.Id });

        var loaded = await _imageUploadRecordRepository.GetByIdAsync(record.Id);
        Assert.NotNull(loaded);
        Assert.Equal((int)UploadStatus.UnderReview, loaded.Status);
    }

    [Fact]
    public async Task ProcessRecord_WhenMistakeUnavailable_ShouldSkipSubmission()
    {
        var groups = new List<ImageGroup>
        {
            new ImageGroup { ImageIndices = new List<int> { 0 }, Subject = 1, Grade = 7 }
        };
        var analyzer = CreateAnalyzer(new AnalysisResult { Groups = groups, Skipped = false });
        var dispatcher = CreateDispatcher(mistakeAvailable: false);

        var record = await SeedRecordAsync("student-1", new List<string>
        {
            "uploads/student-1/2026/06/02/record/upload_0.jpg"
        });

        await RunWorkerAndProcessAsync(analyzer.Object, dispatcher.Object, new List<Guid> { record.Id }, vlConfigured: true);

        var loaded = await _imageUploadRecordRepository.GetByIdAsync(record.Id);
        Assert.NotNull(loaded);
        Assert.Equal((int)UploadStatus.UnderReview, loaded.Status);
        dispatcher.Verify(x => x.SubmitMistakeUploadAsync(
            It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<IReadOnlyList<string>>(), It.IsAny<string?>(),
            It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private Mock<IUploadAnalyzer> CreateAnalyzer(AnalysisResult result)
    {
        var mock = new Mock<IUploadAnalyzer>();
        mock.Setup(x => x.AnalyzeAsync(It.IsAny<string>(), It.IsAny<List<string>>()))
            .ReturnsAsync(result);
        return mock;
    }

    private Mock<IUploadDispatcher> CreateDispatcher(bool mistakeAvailable = true)
    {
        var mock = new Mock<IUploadDispatcher>();
        mock.Setup(x => x.IsMistakeServiceAvailableAsync())
            .ReturnsAsync(mistakeAvailable);
        return mock;
    }

    private async Task<ImageUploadRecordModel> SeedRecordAsync(string studentId, List<string> imagePaths)
    {
        var record = new ImageUploadRecordModel
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            Status = (int)UploadStatus.Pending,
            ImagePaths = imagePaths,
            ImageRotations = new List<int>(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        await _imageUploadRecordRepository.AddAsync(record);
        await _unitOfWork.SaveChangesAsync();
        return record;
    }

    private async Task RunWorkerAndProcessAsync(
        IUploadAnalyzer analyzer,
        IUploadDispatcher dispatcher,
        List<Guid> recordIds,
        bool vlConfigured = false)
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => _imageUploadRecordRepository);
        services.AddScoped(_ => _unitOfWork);
        services.AddSingleton(analyzer);
        services.AddSingleton(dispatcher);

        var sp = services.BuildServiceProvider();
        var logger = new Mock<ILogger<UploadAnalysisWorker>>();

        var worker = new UploadAnalysisWorker(
            sp,
            _uploadAnalysisQueue,
            logger.Object,
            vlConfigured ? VlOptionsConfigured() : VlOptionsNotConfigured());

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

    private static IOptions<VlAnalyzerOptions> VlOptionsNotConfigured()
    {
        return Options.Create(new VlAnalyzerOptions { ApiKey = string.Empty });
    }

    private static IOptions<VlAnalyzerOptions> VlOptionsConfigured()
    {
        return Options.Create(new VlAnalyzerOptions { ApiKey = "test-api-key", Model = "qwen-vl-max", ApiBaseUrl = "http://localhost:8000" });
    }

    private static async Task InvokeExecuteAsync(UploadAnalysisWorker worker, CancellationToken token)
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
