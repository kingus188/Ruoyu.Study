using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Host.Services.VlImageAnalysis;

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
        IOptions<VlAnalyzerOptions> vlOptions)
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
            _logger.LogInformation("VL analyzer is not configured (no API key). Worker will mark records as Completed for admin manual handling.");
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
        try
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

        if (record.ImagePaths == null || record.ImagePaths.Count == 0)
        {
            _logger.LogInformation("Upload record {RecordId} has no images, marking as Completed", recordId);
            await MarkCompletedAsync(recordId, uploadRecordRepo, unitOfWork).ConfigureAwait(false);
            return;
        }
        try
        {
            record.Status = (int)UploadStatus.Processing;
            record.UpdatedAt = DateTimeOffset.UtcNow;
            await uploadRecordRepo.UpdateAsync(record).ConfigureAwait(false);
            await unitOfWork.SaveChangesAsync().ConfigureAwait(false);
            _logger.LogDebug("Marked {RecordId} as Processing", recordId);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogDebug(ex, "Upload record {RecordId} has been modified by another instance, skipping", recordId);
            return;
        }

        try
        {
            if (_vlOptions.IsConfigured)
            {
                var analysisResult = await analyzer.AnalyzeAsync(record.StudentId, record.ImagePaths.Select(e => e.Path).ToList()).ConfigureAwait(false);

                if (analysisResult.Skipped)
                {
                    _logger.LogInformation(
                        "Upload record {RecordId} VL analysis skipped, marking as Completed for admin manual handling",
                        recordId);
                }
                else if (analysisResult.HasGroups)
                {
                    var dispatcher = scope.ServiceProvider.GetRequiredService<IUploadDispatcher>();
                    var createdCount = 0;

                    // Health check before submitting to mistake service
                    var isMistakeAvailable = await dispatcher.IsMistakeServiceAvailableAsync().ConfigureAwait(false);
                    if (!isMistakeAvailable)
                    {
                        _logger.LogWarning("Mistake service unavailable, skipping mistake submission for record {RecordId}", recordId);
                    }
                    else
                    {

                    _logger.LogDebug(
                        "Upload record {RecordId}: Start processing {GroupCount} analysis groups, record image paths: {ImagePaths}",
                        recordId, analysisResult.Groups.Count, string.Join(" | ", record.ImagePaths.Select((p, i) => $"[{i}]={p.Path}")));

                    for (int groupIdx = 0; groupIdx < analysisResult.Groups.Count; groupIdx++)
                    {
                        var group = analysisResult.Groups[groupIdx];
                        _logger.LogDebug(
                            "Upload record {RecordId}: Processing group {GroupIdx}/{TotalGroups}, indices={Indices}, subject={Subject}, grade={Grade}, description=\"{Description}\"",
                            recordId, groupIdx, analysisResult.Groups.Count, string.Join(",", group.ImageIndices), group.Subject, group.Grade, group.Description);

                        if (group.ImageIndices == null || group.ImageIndices.Count == 0)
                        {
                            _logger.LogWarning("Upload record {RecordId}: Group {GroupIdx} skipped (no imageIndices)", recordId, groupIdx);
                            continue;
                        }

                        var selectedImagePaths = group.ImageIndices
                            .Where(idx => idx >= 0 && idx < record.ImagePaths.Count)
                            .Distinct()
                            .Select(idx => record.ImagePaths[idx].Path)
                            .ToList();

                        _logger.LogDebug(
                            "Upload record {RecordId}: Group {GroupIdx} selected image paths: {SelectedPaths}",
                            recordId, groupIdx, string.Join(" | ", selectedImagePaths.Select((p, i) => $"[{i}]={p}")));

                        if (selectedImagePaths.Count == 0)
                        {
                            _logger.LogWarning("Upload record {RecordId}: Group {GroupIdx} skipped (no valid paths)", recordId, groupIdx);
                            continue;
                        }

                        var comments = group.Description ?? record.Comments ?? string.Empty;

                        try
                        {
                            _logger.LogDebug(
                                "Upload record {RecordId}: Submitting mistake for group {GroupIdx}...",
                                recordId, groupIdx);

                            var submitResponse = await dispatcher.SubmitMistakeUploadAsync(
                                record.StudentId,
                                group.Subject,
                                group.Grade,
                                selectedImagePaths,
                                comments,
                                record.Id.ToString(),
                                cancellationToken).ConfigureAwait(false);

                            if (submitResponse.Success)
                            {
                                createdCount++;
                                _logger.LogInformation(
                                    "Upload record {RecordId}: Group {GroupIdx} created mistake item(s): {ItemIds}",
                                    recordId, groupIdx, string.Join(",", submitResponse.CreatedItemIds));
                            }
                            else
                            {
                                _logger.LogWarning(
                                    "Upload record {RecordId}: Group {GroupIdx} failed to create mistake: {Error}",
                                    recordId, groupIdx, submitResponse.ErrorMessage);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex,
                                "Upload record {RecordId}: Group {GroupIdx} threw exception during SubmitMistakeUpload",
                                recordId, groupIdx);
                        }
                    }

                    _logger.LogInformation(
                        "Upload record {RecordId}: Analysis complete. Created {CreatedCount}/{TotalGroups} mistake items.",
                        recordId, createdCount, analysisResult.Groups.Count);
                    } // end else (mistake available)
                }
                else
                {
                    _logger.LogInformation(
                        "Upload record {RecordId} VL analysis returned no groups, marking as Completed for admin manual handling",
                        recordId);
                }
            }
            else
            {
                _logger.LogInformation(
                    "Upload record {RecordId} VL not configured, marking as Completed for admin manual handling",
                    recordId);
            }

            await MarkCompletedAsync(recordId, uploadRecordRepo, unitOfWork).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to analyze upload record {RecordId}", recordId);
            await MarkFailedAsync(recordId, uploadRecordRepo, unitOfWork).ConfigureAwait(false);
        }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Worker] UNCAUGHT in ProcessRecordAsync for {RecordId}", recordId);
        }
    }

    private async Task MarkCompletedAsync(Guid recordId, IImageUploadRecordRepository repo, IUnitOfWork uow)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            var record = await repo.GetByIdAsync(recordId).ConfigureAwait(false);
            if (record == null)
            {
                _logger.LogDebug("Record {RecordId} no longer exists, skipping", recordId);
                return;
            }

            if (record.Status == (int)UploadStatus.Processing)
            {
                return;
            }

            record.Status = (int)UploadStatus.Processing;
            record.UpdatedAt = DateTimeOffset.UtcNow;
            await repo.UpdateAsync(record).ConfigureAwait(false);

            try
            {
                await uow.SaveChangesAsync().ConfigureAwait(false);
                return;
            }
            catch (DbUpdateConcurrencyException)
            {
                _logger.LogDebug("Concurrency updating record {RecordId} to Completed, attempt {Attempt}", recordId, attempt + 1);
            }
        }
        _logger.LogWarning("Failed to mark record {RecordId} as Completed after 3 attempts", recordId);
    }

    private async Task MarkFailedAsync(Guid recordId, IImageUploadRecordRepository repo, IUnitOfWork uow)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            var record = await repo.GetByIdAsync(recordId).ConfigureAwait(false);
            if (record == null) return;

            record.Status = (int)UploadStatus.Pending;
            record.UpdatedAt = DateTimeOffset.UtcNow;
            await repo.UpdateAsync(record).ConfigureAwait(false);

            try
            {
                await uow.SaveChangesAsync().ConfigureAwait(false);
                return;
            }
            catch (DbUpdateConcurrencyException)
            {
                _logger.LogDebug("Concurrency updating record {RecordId} to Pending (retry), attempt {Attempt}", recordId, attempt + 1);
            }
        }
    }
}
