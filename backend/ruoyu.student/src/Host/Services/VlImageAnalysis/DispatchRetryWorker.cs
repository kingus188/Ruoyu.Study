using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Host.Services.VlImageAnalysis;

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
        // 不再使用这个重试功能，因为现在由管理员手动分配
        _logger.LogDebug("Dispatch retry worker is disabled, no action taken");
        await Task.CompletedTask;
    }
}
