using Microsoft.Extensions.Logging;
using Qz.Infra.Auth.WebApi.Background;
using Qz.Infra.Database;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Database.Entity;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Study;

namespace Ruoyu.App.Study.Service.Background;

internal class HourlyTask : HeartbeatAction
{
    public HourlyTask(ILogger logger) : base(logger)
    {
    }

    protected override string Name => "Hourly Task";

    public override bool ShouldExecute()
    {
        var now = DateTime.UtcNow;

#if DEBUG
        return LastExecutionTime == DateTime.MinValue
               || now.Subtract(LastExecutionTime) >= TimeSpan.FromMinutes(5);
#else
        return LastExecutionTime == DateTime.MinValue
               || now.Subtract(LastExecutionTime) >= TimeSpan.FromMinutes(50);
#endif
    }

    protected override void DoWork()
    {
        SystemLogService.Add(new SystemLogEntity
        {
            Logger = "Background",
            Message = $"{Name} started"
        });

        var allMistake = MistakeService.AllReviewTask(StudentDb.GetIfExist);
        if(allMistake.Count < 1)
        {
            return;
        }

        var mainDb = DbContainer.Get<MainDbEngine>();
        mainDb.Executor.Transaction(tran =>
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
                    MistakeService.AddReviewMistakeEntity(mainDb, tran, review);
                }
            }
        });
    }
}