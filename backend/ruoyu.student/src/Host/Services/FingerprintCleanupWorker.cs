using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Host.Services;

public class FingerprintCleanupOptions
{
    public int IntervalHours { get; set; } = 6;
    public int CompletedRetentionDays { get; set; } = 30;
    public int FailedRetentionDays { get; set; } = 7;
    public int ReturnedRetentionDays { get; set; } = 30;
    public int StalePendingRetentionDays { get; set; } = 7;
    public int BatchSize { get; set; } = 500;
}

public class FingerprintCleanupWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<FingerprintCleanupWorker> _logger;
    private readonly TimeSpan _interval;

    public FingerprintCleanupWorker(
        IServiceProvider serviceProvider,
        IOptions<FingerprintCleanupOptions> options,
        ILogger<FingerprintCleanupWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _interval = TimeSpan.FromHours(options.Value.IntervalHours);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Fingerprint cleanup background service started");

        await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken).ConfigureAwait(false);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CleanupAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Fingerprint cleanup task failed");
            }

            await Task.Delay(_interval, stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task CleanupAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting fingerprint cleanup...");

        using var scope = _serviceProvider.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<FingerprintCleanupOptions>>().Value;
        var uploadRecordRepo = scope.ServiceProvider.GetRequiredService<IImageUploadRecordRepository>();
        var fingerprintRepo = scope.ServiceProvider.GetRequiredService<IImageFingerprintRepository>();
        var ossService = scope.ServiceProvider.GetRequiredService<IOssService>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var now = DateTimeOffset.UtcNow;
        var totalDeleted = 0;

        totalDeleted += await CleanupByStatusAsync(
            uploadRecordRepo, fingerprintRepo, ossService, unitOfWork,
            (int)UploadStatus.Completed,
            now.AddDays(-options.CompletedRetentionDays),
            "Completed",
            options.BatchSize,
            cancellationToken).ConfigureAwait(false);

        totalDeleted += await CleanupByStatusAsync(
            uploadRecordRepo, fingerprintRepo, ossService, unitOfWork,
            (int)UploadStatus.Failed,
            now.AddDays(-options.FailedRetentionDays),
            "Failed",
            options.BatchSize,
            cancellationToken).ConfigureAwait(false);

        totalDeleted += await CleanupByStatusAsync(
            uploadRecordRepo, fingerprintRepo, ossService, unitOfWork,
            (int)UploadStatus.Returned,
            now.AddDays(-options.ReturnedRetentionDays),
            "Returned",
            options.BatchSize,
            cancellationToken).ConfigureAwait(false);

        totalDeleted += await CleanupByStatusAsync(
            uploadRecordRepo, fingerprintRepo, ossService, unitOfWork,
            (int)UploadStatus.Pending,
            now.AddDays(-options.StalePendingRetentionDays),
            "StalePending",
            options.BatchSize,
            cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Fingerprint cleanup completed. Total records deleted: {TotalDeleted}", totalDeleted);
    }

    private async Task<int> CleanupByStatusAsync(
        IImageUploadRecordRepository uploadRecordRepo,
        IImageFingerprintRepository fingerprintRepo,
        IOssService ossService,
        IUnitOfWork unitOfWork,
        int status,
        DateTimeOffset cutoff,
        string statusLabel,
        int batchSize,
        CancellationToken cancellationToken)
    {
        var totalDeleted = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            var records = await uploadRecordRepo.GetExpiredRecordsAsync(status, cutoff, batchSize).ConfigureAwait(false);
            if (records.Count == 0) break;

            foreach (var record in records)
            {
                if (status == (int)UploadStatus.Completed && record.Classification == 2)
                {
                    continue;
                }

                await fingerprintRepo.RemoveByUploadRecordIdAsync(record.Id).ConfigureAwait(false);
                await uploadRecordRepo.DeleteAsync(record.Id).ConfigureAwait(false);
                await unitOfWork.SaveChangesAsync().ConfigureAwait(false);

                if (record.ImagePaths.Count > 0)
                {
                    await SafeDeleteOssFilesAsync(ossService, record.ImagePaths, $"Cleanup-{statusLabel}").ConfigureAwait(false);
                }

                totalDeleted++;
            }
        }

        if (totalDeleted > 0)
        {
            _logger.LogInformation("Cleaned up {Count} {Status} upload records (cutoff: {Cutoff:yyyy-MM-dd})",
                totalDeleted, statusLabel, cutoff);
        }

        return totalDeleted;
    }

    private static async Task SafeDeleteOssFilesAsync(IOssService ossService, IEnumerable<string> paths, string operation)
    {
        foreach (var path in paths)
        {
            try
            {
                await ossService.DeleteAsync(path).ConfigureAwait(false);
            }
            catch
            {
            }
        }
    }
}
