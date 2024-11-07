using Microsoft.Extensions.Logging;

namespace Ruoyu.App.Study.Service.Background;

internal abstract class MyTaskBase
{
    private DateTime _lastExecutionTime;
    protected readonly ILogger Logger;

    protected MyTaskBase(ILogger logger)
    {
        Logger = logger;
    }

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
                    Logger.LogInformation($"Executing {TaskName()} task at: {DateTimeOffset.UtcNow}");
                    DoWork();
                    Logger.LogInformation($"Completed {TaskName()} task at: {DateTimeOffset.UtcNow}");
                }
                finally
                {
                    // 更新上次执行时间
                    _lastExecutionTime = DateTime.UtcNow;
                }
            }, stoppingToken);
        }
    }

    protected abstract string TaskName();

    protected abstract bool ShouldExecute(DateTime lastExecutionTime);

    protected abstract void DoWork();
}