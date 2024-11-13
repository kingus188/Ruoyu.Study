using Microsoft.Extensions.Logging;

namespace Ruoyu.App.Study.Service.Background;

internal abstract class BackgroundTaskBase
{
    private DateTime _lastExecutionTime;
    protected readonly ILogger Logger;

    protected BackgroundTaskBase(ILogger logger)
    {
        Logger = logger;
    }

    internal abstract string TaskName { get; }

    internal async Task TryRunAsync(CancellationToken stoppingToken)
    {
        // 检查是否需要执行任务
        if (ShouldExecute(_lastExecutionTime))
        {
            // 使用 Task.Run 在后台线程上执行 DoWork 方法，并传递 CancellationToken
            await Task.Run(() =>
            {
                try
                {
                    Logger.LogInformation($"Starting {TaskName} at: {DateTimeOffset.UtcNow.AddHours(8)}");
                    DoWork();
                    Logger.LogInformation($"Completed {TaskName} at: {DateTimeOffset.UtcNow.AddHours(8)}");
                }
                finally
                {
                    // 更新上次执行时间
                    _lastExecutionTime = DateTime.UtcNow;
                }
            }, stoppingToken);
        }
    }

    protected abstract bool ShouldExecute(DateTime lastExecutionTime);

    protected abstract void DoWork();
}