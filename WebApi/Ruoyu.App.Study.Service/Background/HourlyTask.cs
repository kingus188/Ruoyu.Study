using Microsoft.Extensions.Logging;
using Qz.Infra.Auth.WebApi.Background;
using Ruoyu.Domain;
using Ruoyu.Infrastructure.Database.Entity;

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

        //var allMistake = MistakeService.AllNeedReviewMistake(StudentDb.GetIfExist);
        //if(allMistake.Count < 1)
        //{
        //    return;
        //}

        //var mainDb = DbContainer.Get<StudyDbEngine>();
        //mainDb.Executor.Transaction(tran =>
        //{
        //    foreach (var item in allMistake)
        //    {
        //        foreach (var mistake in item.Value)
        //        {
        //            var review = new ReviewMistakeEntity
        //            {
        //                StudentId = item.Key,
        //                Subject = mistake.Subject,
        //                MistakeId = mistake.Id
        //            };
        //            mainDb.AddReviewMistakeEntity(tran, review);
        //        }
        //    }
        //});
    }
}