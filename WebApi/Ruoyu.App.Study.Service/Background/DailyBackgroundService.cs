using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Qz.Infra.Database;
using Ruoyu.Infrastructure.Database;
using Ruoyu.Infrastructure.Database.Entity;

namespace Ruoyu.App.Study.Service.Background;

public class DailyBackgroundService : BackgroundService
{
    private DateTime _lastExecutionTime;
    private readonly ILogger<DailyBackgroundService> _logger;

    public DailyBackgroundService(ILogger<DailyBackgroundService> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Starting daily background service...");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // 检查是否需要执行任务
                if (ShouldExecute(_lastExecutionTime))
                {
                    // 使用 Task.Run 在后台线程上执行 DoWork 方法，并传递 CancellationToken
                    await Task.Run(() =>
                    {
                        try
                        {
                            _logger.LogInformation("Executing daily background task at: {time}", DateTimeOffset.UtcNow);
                            DoWork();
                            _logger.LogInformation("Completed processing task at: {time}", DateTimeOffset.UtcNow);
                        }
                        finally
                        {
                            // 更新上次执行时间
                            _lastExecutionTime = DateTime.UtcNow;
                        }
                    }, stoppingToken);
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

    private bool ShouldExecute(DateTime lastExecutionTime)
    {
        // 获取当前时间（假设为UTC时间）
        var now = DateTime.UtcNow;

        // 判断当前时间是否达到执行的运行时间
        var isExecutionTime = now.AddHours(8).Hour == 3; // 中国凌晨3点

        // 检查距离上次执行时间是否超过2小时
        var isMoreThanTwoHoursSinceLastExecution = 
            lastExecutionTime == DateTime.MinValue 
            || now.Subtract(lastExecutionTime) >= TimeSpan.FromHours(2);

        // 如果当前时间为凌晨4点，并且距离上次执行时间超过2小时，则返回true
        return isExecutionTime && isMoreThanTwoHoursSinceLastExecution;
    }

    private void DoWork()
    {
        var sysLogEntity = new SystemLogEntity
        {
            Id = Guid.NewGuid().ToString(),
            Date = DateTime.UtcNow,
            Logger = "Background",
            Message = "Background task started"
        };

        var dbEngine = DbContainer.Get<RuoyuDbEngine>();
        dbEngine.Insert(sysLogEntity);
    }
}