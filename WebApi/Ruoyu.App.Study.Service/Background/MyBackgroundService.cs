using Microsoft.Extensions.Logging;
using Qz.Infra.Auth.WebApi.Background;

namespace Ruoyu.App.Study.Service.Background;

public class MyBackgroundService : HeartbeatService
{
    private static readonly TimeSpan HeartBeat = TimeSpan.FromMinutes(10);

    public MyBackgroundService(ILogger<HeartbeatService> logger)
        : base(logger, HeartBeat, BuildWorker(logger))
    {
    }

    private static List<IHeartbeatAction> BuildWorker(ILogger logger)
    {
        return
        [
            //new DailyTask(logger),
            //new HourlyTask(logger)
        ];
    }
}