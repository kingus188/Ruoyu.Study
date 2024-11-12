using Microsoft.Extensions.Logging;
using Ruoyu.Domain;
using Ruoyu.Infrastructure.Database.Entity;

namespace Ruoyu.App.Study.Service.Background;

internal class DailyTask : BackgroundTaskBase
{
    public DailyTask(ILogger logger) : base(logger)
    {
    }

    protected override string TaskName()
    {
        return "DailyTask";
    }

    protected override bool ShouldExecute(DateTime lastExecutionTime)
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

    protected override void DoWork()
    {
        var sysLogEntity = new SystemLogEntity
        {
            Date = DateTime.UtcNow,
            Logger = "Background",
            Message = "Background task started"
        };
        SystemLogService.Add(sysLogEntity);
    }
}