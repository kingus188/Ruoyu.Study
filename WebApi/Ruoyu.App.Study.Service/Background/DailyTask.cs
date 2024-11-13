using Microsoft.Extensions.Logging;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Database.Entity;

namespace Ruoyu.App.Study.Service.Background;

internal class DailyTask : BackgroundTaskBase
{
    public DailyTask(ILogger logger) : base(logger)
    {
    }

    internal override string TaskName => "Daily Task";

    protected override bool ShouldExecute(DateTime lastExecutionTime)
    {
        // 获取当前时间（假设为UTC时间）
        var now = DateTime.UtcNow;

        // 判断当前时间是否达到执行的运行时间
        var isExecutionTime = now.AddHours(8).Hour == 1; // 中国凌晨1点

        // 检查距离上次执行时间是否超过2小时
        var isMoreThanTwoHoursSinceLastExecution =
            lastExecutionTime == DateTime.MinValue
            || now.Subtract(lastExecutionTime) >= TimeSpan.FromHours(2);

        // 如果当前时间为凌晨2点，并且距离上次执行时间超过2小时，则返回true
        return isExecutionTime && isMoreThanTwoHoursSinceLastExecution;
    }

    protected override void DoWork()
    {
        SystemLogService.Add(new SystemLogEntity
        {
            Logger = "Background",
            Message = $"{TaskName} started"
        });

        var allMistake = MistakeService.AllUnarchivedMistake(StudentDb.Get);
        if (allMistake.Count < 1)
        {
            return;
        }
    }
}