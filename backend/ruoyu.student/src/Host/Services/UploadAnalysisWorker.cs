using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Host.Services;

public class UploadAnalysisWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IUploadAnalysisQueue _queue;
    private readonly ILogger<UploadAnalysisWorker> _logger;

    public UploadAnalysisWorker(
        IServiceProvider serviceProvider,
        IUploadAnalysisQueue queue,
        ILogger<UploadAnalysisWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _queue = queue;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Upload analysis worker started");

        await RecoverPendingRecordsAsync(stoppingToken).ConfigureAwait(false);

        while (!stoppingToken.IsCancellationRequested)
        {
            Guid recordId;
            try
            {
                recordId = await _queue.DequeueAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            await ProcessRecordAsync(recordId, stoppingToken).ConfigureAwait(false);
        }

        _logger.LogInformation("Upload analysis worker stopped");
    }

    private async Task RecoverPendingRecordsAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var uploadRecordRepo = scope.ServiceProvider.GetRequiredService<IImageUploadRecordRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var staleRecords = await uploadRecordRepo.GetByStatusAsync((int)UploadStatus.Processing, 100).ConfigureAwait(false);
            var resetCount = 0;
            foreach (var record in staleRecords)
            {
                try
                {
                    record.Status = (int)UploadStatus.Pending;
                    record.UpdatedAt = DateTimeOffset.UtcNow;
                    await uploadRecordRepo.UpdateAsync(record).ConfigureAwait(false);
                    await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
                    resetCount++;
                }
                catch (DbUpdateConcurrencyException)
                {
                    _logger.LogDebug("Stale record {RecordId} was already updated by another instance, skipping", record.Id);
                }
            }

            if (resetCount > 0)
            {
                _logger.LogInformation("Reset {Count} stale Processing records back to Pending", resetCount);
            }

            var pendingRecords = await uploadRecordRepo.GetByStatusAsync((int)UploadStatus.Pending, 1000).ConfigureAwait(false);
            foreach (var record in pendingRecords)
            {
                _queue.Enqueue(record.Id);
            }

            if (pendingRecords.Count > 0)
            {
                _logger.LogInformation("Enqueued {Count} Pending records for analysis", pendingRecords.Count);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to recover pending records during startup");
        }
    }

    private async Task ProcessRecordAsync(Guid recordId, CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var uploadRecordRepo = scope.ServiceProvider.GetRequiredService<IImageUploadRecordRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var analyzer = scope.ServiceProvider.GetRequiredService<IUploadAnalyzer>();

        var record = await uploadRecordRepo.GetByIdAsync(recordId).ConfigureAwait(false);
        if (record == null)
        {
            _logger.LogWarning("Upload record {RecordId} not found, skipping", recordId);
            return;
        }

        if (record.Status != (int)UploadStatus.Pending)
        {
            _logger.LogDebug("Upload record {RecordId} status is {Status}, skipping", recordId, record.Status);
            return;
        }

        try
        {
            record.Status = (int)UploadStatus.Processing;
            record.UpdatedAt = DateTimeOffset.UtcNow;
            await uploadRecordRepo.UpdateAsync(record).ConfigureAwait(false);
            await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
            record.Version++;
        }
        catch (DbUpdateConcurrencyException)
        {
            _logger.LogDebug("Upload record {RecordId} has been modified by another instance, skipping", recordId);
            return;
        }

        try
        {
            var classification = await analyzer.AnalyzeAsync(record.StudentId, record.ImagePaths).ConfigureAwait(false);

            try
            {
                record.Status = (int)UploadStatus.Completed;
                record.Classification = (int)classification;
                record.UpdatedAt = DateTimeOffset.UtcNow;
                await uploadRecordRepo.UpdateAsync(record).ConfigureAwait(false);
                await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
                record.Version++;

                _logger.LogInformation("Analyzed upload record {RecordId}: {Classification}", recordId, classification);
            }
            catch (DbUpdateConcurrencyException)
            {
                _logger.LogWarning("Upload record {RecordId} has been modified by another instance after analysis", recordId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to analyze upload record {RecordId}", recordId);

            try
            {
                record.Status = (int)UploadStatus.Failed;
                record.UpdatedAt = DateTimeOffset.UtcNow;
                await uploadRecordRepo.UpdateAsync(record).ConfigureAwait(false);
                await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
            }
            catch (DbUpdateConcurrencyException)
            {
                _logger.LogWarning("Failed to mark upload record {RecordId} as failed due to concurrency", recordId);
            }
        }
    }
}
