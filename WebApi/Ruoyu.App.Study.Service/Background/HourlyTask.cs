using Microsoft.Extensions.Logging;

namespace Ruoyu.App.Study.Service.Background;

internal class HourlyTask : MyTaskBase
{
    public HourlyTask(ILogger logger) : base(logger)
    {
    }

    protected override string TaskName()
    {
        throw new NotImplementedException();
    }

    protected override bool ShouldExecute(DateTime lastExecutionTime)
    {
        throw new NotImplementedException();
    }

    protected override void DoWork()
    {
        throw new NotImplementedException();
    }
}