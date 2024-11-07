using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ruoyu.App.Study.Service.Background;

public class MyBackgroundService : BackgroundService
{
    private readonly ILogger<MyBackgroundService> _logger;

    public MyBackgroundService(ILogger<MyBackgroundService> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Starting daily background service...");

        var dailyTask = new DailyTask(_logger);
        var hourlyTask = new HourlyTask(_logger);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await hourlyTask.TryRunAsync(stoppingToken);
                await dailyTask.TryRunAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // 如果任务被取消，通常不需要处理
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while executing the background task.");
            }

            // 间隔一段时间再检查是否需要执行任务
            await Task.Delay(TimeSpan.FromMinutes(10), stoppingToken);
        }

        _logger.LogInformation("Daily background service stopped.");
    }
}