using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Host.Services;

public class UploadAnalysisWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IUploadAnalysisQueue _queue;
    private readonly ILogger<UploadAnalysisWorker> _logger;
    private readonly VlAnalyzerOptions _vlOptions;

    public UploadAnalysisWorker(
        IServiceProvider serviceProvider,
        IUploadAnalysisQueue queue,
        ILogger<UploadAnalysisWorker> logger,
        Microsoft.Extensions.Options.IOptions<VlAnalyzerOptions> vlOptions)
    {
        _serviceProvider = serviceProvider;
        _queue = queue;
        _logger = logger;
        _vlOptions = vlOptions.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_vlOptions.IsConfigured)
        {
            _logger.LogInformation("VL analyzer is not configured (no API key), upload analysis worker will not process records. Admin must handle manually.");
        }
        else
        {
            _logger.LogInformation("Upload analysis worker started with VL model: {Model}", _vlOptions.Model);
        }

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

            if (!_vlOptions.IsConfigured)
            {
                _logger.LogInformation("VL analyzer not configured, skipping pending records recovery");
                return;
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
        var dispatcher = scope.ServiceProvider.GetRequiredService<IUploadDispatcher>();
        var studentProfileRepo = scope.ServiceProvider.GetRequiredService<IStudentProfileRepository>();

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

        if (!_vlOptions.IsConfigured)
        {
            _logger.LogDebug("VL analyzer not configured, skipping record {RecordId} (leaving as Pending for admin)", recordId);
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
            var analysisResult = await analyzer.AnalyzeAsync(record.StudentId, record.ImagePaths).ConfigureAwait(false);

            try
            {
                record.Status = (int)UploadStatus.Completed;
                record.Classification = (int)analysisResult.Classification;
                if (analysisResult.Subject > 0) record.Subject = analysisResult.Subject;
                if (analysisResult.Grade > 0) record.Grade = analysisResult.Grade;
                record.UpdatedAt = DateTimeOffset.UtcNow;
                await uploadRecordRepo.UpdateAsync(record).ConfigureAwait(false);
                await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
                record.Version++;

                _logger.LogInformation(
                    "Analyzed upload record {RecordId}: {Classification}, subject={Subject}, grade={Grade}",
                    recordId, analysisResult.Classification, analysisResult.Subject, analysisResult.Grade);
            }
            catch (DbUpdateConcurrencyException)
            {
                _logger.LogWarning("Upload record {RecordId} has been modified by another instance after analysis", recordId);
                return;
            }

            var classification = analysisResult.Classification;
            if (classification == UploadClassification.Homework || classification == UploadClassification.Mistake)
            {
                try
                {
                    await DispatchAndDeleteAsync(record, classification, uploadRecordRepo, unitOfWork, dispatcher, studentProfileRepo).ConfigureAwait(false);
                }
                catch (Exception dispatchEx)
                {
                    _logger.LogError(dispatchEx, "Failed to dispatch upload record {RecordId}, but analysis was successful", recordId);
                }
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

    private async Task DispatchAndDeleteAsync(
        ImageUploadRecordModel record,
        UploadClassification classification,
        IImageUploadRecordRepository uploadRecordRepo,
        IUnitOfWork unitOfWork,
        IUploadDispatcher dispatcher,
        IStudentProfileRepository studentProfileRepo)
    {
        var studentId = record.StudentId;

        if (string.IsNullOrWhiteSpace(studentId) || studentId == Guid.Empty.ToString())
        {
            _logger.LogWarning(
                "Cannot dispatch upload record {RecordId}: studentId is invalid or empty",
                record.Id);
            return;
        }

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

        if (classification == UploadClassification.Homework)
        {
            if (!await dispatcher.IsHomeworkServiceAvailableAsync())
            {
                _logger.LogInformation(
                    "Homework service is not available, skipping dispatch for record {RecordId}",
                    record.Id);
                return;
            }

            var dispatchResult = await dispatcher.DispatchToHomeworkAsync(
                studentId, subject, grade, record.ImagePaths, record.Comments).ConfigureAwait(false);

            if (dispatchResult)
            {
                await DeleteRecordAsync(record, uploadRecordRepo, unitOfWork).ConfigureAwait(false);
            }
        }
        else
        {
            if (!await dispatcher.IsMistakeServiceAvailableAsync())
            {
                _logger.LogInformation(
                    "Mistake service is not available, skipping dispatch for record {RecordId}",
                    record.Id);
                return;
            }

            var dispatchResult = await dispatcher.DispatchToMistakeAsync(
                studentId, subject, grade, record.ImagePaths, record.Comments, record.Id.ToString()).ConfigureAwait(false);

            if (dispatchResult)
            {
                _logger.LogInformation(
                    "Dispatched upload record {RecordId} to mistake service, keeping record for teacher review",
                    record.Id);
            }
        }
    }

    private async Task DeleteRecordAsync(
        ImageUploadRecordModel record,
        IImageUploadRecordRepository uploadRecordRepo,
        IUnitOfWork unitOfWork)
    {
        try
        {
            await uploadRecordRepo.DeleteAsync(record.Id).ConfigureAwait(false);
            await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
            _logger.LogInformation(
                "Deleted upload record {RecordId} after successful dispatch",
                record.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to delete upload record {RecordId} after dispatch, record will remain as Completed",
                record.Id);
        }
    }
}
