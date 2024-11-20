using Microsoft.Extensions.Logging;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Tools;

namespace Ruoyu.App.Study.Service.Background;

internal class DailyTask : BackgroundTaskBase
{
    public DailyTask(ILogger logger) : base(logger)
    {
    }

    internal override string TaskName => "Daily Task";

    protected override bool ShouldExecute(DateTime lastExecutionTime)
    {
        var now = DateTime.UtcNow;

        // 判断当前时间是否达到执行的运行时间
        var isExecutionHour = now.AddHours(8).Hour == 16;

        // 检查距离上次执行时间是否超过2小时
        var isMoreThanTwoHoursSinceLastExecution =
            lastExecutionTime == DateTime.MinValue
            || now.Subtract(lastExecutionTime) >= TimeSpan.FromHours(2);

        return isExecutionHour && isMoreThanTwoHoursSinceLastExecution;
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

        foreach (var item in allMistake)
        {
            var stuDb = StudentDb.Get(item.Key);
            foreach(var data in item.Value)
            {
                var entity = stuDb.Select<MistakeEntity>(data.Id).FirstOrDefault();
                if (entity?.Source == null || entity.Source.Length < 1)
                { continue; }

                var picData = TextIn.HandWrittenErase(entity.Source);
                //picData = TextIn.Enhance(picData);
            }
        }
    }
}