using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ruoyu.App.Study.Service.Background;

public class MyBackgroundService : BackgroundService
{
    private readonly ILogger<MyBackgroundService> _logger;
    private readonly List<BackgroundTaskBase> _tasks;

    public MyBackgroundService(ILogger<MyBackgroundService> logger)
    {
        _logger = logger;
        _tasks =
        [
            new DailyTask(_logger),
            new HourlyTask(_logger)
        ];
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Starting daily background service...");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                foreach(var task in _tasks)
                {
                    if(task.ShouldExecute())
                    {
                        await task.TryRunAsync(stoppingToken);
                    }
                }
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