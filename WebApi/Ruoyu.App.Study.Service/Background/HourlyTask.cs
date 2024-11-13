using Microsoft.Extensions.Logging;
using Qz.Infra.Database;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Database.Entity;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Study;

namespace Ruoyu.App.Study.Service.Background;

internal class HourlyTask : BackgroundTaskBase
{
    public HourlyTask(ILogger logger) : base(logger)
    {
    }

    internal override string TaskName => "Hourly Task";

    protected override bool ShouldExecute(DateTime lastExecutionTime)
    {
        var now = DateTime.UtcNow;

        return lastExecutionTime == DateTime.MinValue
            || now.Subtract(lastExecutionTime) >= TimeSpan.FromMinutes(50);
    }

    protected override void DoWork()
    {
        SystemLogService.Add(new SystemLogEntity
        {
            Logger = "Background",
            Message = $"{TaskName} started"
        });

        var allMistake = MistakeService.AllReviewTask(StudentDb.Get);
        if(allMistake.Count < 1)
        {
            return;
        }

        var studyDb = DbContainer.Get<MainDbEngine>();
        studyDb.Executor.Transaction(tran =>
        {
            foreach (var item in allMistake)
            {
                foreach (var mistake in item.Value)
                {
                    var review = new ReviewMistakeEntity
                    {
                        StudentId = item.Key,
                        Subject = mistake.Subject,
                        MistakeId = mistake.Id
                    };
                    MistakeService.AddReviewMistakeEntity(studyDb, tran, review);
                }
            }
        });
    }
}