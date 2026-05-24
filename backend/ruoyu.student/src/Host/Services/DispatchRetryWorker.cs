using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Host.Services;

public class DispatchRetryWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DispatchRetryWorker> _logger;
    private readonly TimeSpan _retryInterval = TimeSpan.FromMinutes(5);

    public DispatchRetryWorker(
        IServiceProvider serviceProvider,
        ILogger<DispatchRetryWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Dispatch retry worker started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RetryPendingDispatchesAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during dispatch retry");
            }

            await Task.Delay(_retryInterval, stoppingToken).ConfigureAwait(false);
        }

        _logger.LogInformation("Dispatch retry worker stopped");
    }

    private async Task RetryPendingDispatchesAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var uploadRecordRepo = scope.ServiceProvider.GetRequiredService<IImageUploadRecordRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IUploadDispatcher>();
        var studentProfileRepo = scope.ServiceProvider.GetRequiredService<IStudentProfileRepository>();

        var completedRecords = await uploadRecordRepo.GetByClassificationAsync(
            (int)UploadClassification.Homework, 100, cancellationToken).ConfigureAwait(false);

        var mistakeRecords = await uploadRecordRepo.GetByClassificationAsync(
            (int)UploadClassification.Mistake, 100, cancellationToken).ConfigureAwait(false);

        var allRecords = completedRecords;
        allRecords.AddRange(mistakeRecords);

        if (allRecords.Count == 0)
        {
            return;
        }

        _logger.LogInformation("Retrying dispatch for {Count} pending records", allRecords.Count);

        var successCount = 0;
        var skippedCount = 0;

        foreach (var record in allRecords)
        {
            if (cancellationToken.IsCancellationRequested) break;

            var classification = (UploadClassification)record.Classification;

            if (classification == UploadClassification.Homework)
            {
                if (!await dispatcher.IsHomeworkServiceAvailableAsync())
                {
                    _logger.LogDebug("Homework service unavailable, skipping retry");
                    skippedCount++;
                    continue;
                }
            }
            else if (classification == UploadClassification.Mistake)
            {
                if (!await dispatcher.IsMistakeServiceAvailableAsync())
                {
                    _logger.LogDebug("Mistake service unavailable, skipping retry");
                    skippedCount++;
                    continue;
                }
            }

            var studentId = record.StudentId;
            int grade = 0;

            if (Guid.TryParse(studentId, out var studentGuid))
            {
                var profile = await studentProfileRepo.GetByIdAsync(studentGuid).ConfigureAwait(false);
                if (profile != null)
                {
                    grade = (int)profile.Grade;
                }
            }

            int subject = record.Subject;
            bool dispatchResult = false;

            if (classification == UploadClassification.Homework)
            {
                dispatchResult = await dispatcher.DispatchToHomeworkAsync(
                    studentId, subject, grade, record.ImagePaths, record.Comments).ConfigureAwait(false);
            }
            else
            {
                dispatchResult = await dispatcher.DispatchToMistakeAsync(
                    studentId, subject, grade, record.ImagePaths, record.Comments, record.Id.ToString()).ConfigureAwait(false);
            }

            if (dispatchResult)
            {
                if (classification == UploadClassification.Homework)
                {
                    try
                    {
                        await uploadRecordRepo.DeleteAsync(record.Id).ConfigureAwait(false);
                        await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
                        successCount++;
                        _logger.LogInformation(
                            "Retry succeeded: deleted upload record {RecordId} after successful dispatch",
                            record.Id);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to delete record {RecordId} after retry dispatch", record.Id);
                    }
                }
                else
                {
                    successCount++;
                    _logger.LogInformation(
                        "Retry succeeded: dispatched upload record {RecordId} to mistake service, keeping record for teacher review",
                        record.Id);
                }
            }
        }

        _logger.LogInformation(
            "Dispatch retry completed: {SuccessCount} succeeded, {SkippedCount} skipped, {Total} total",
            successCount, skippedCount, allRecords.Count);
    }
}
