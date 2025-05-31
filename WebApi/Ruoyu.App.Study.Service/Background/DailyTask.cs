using Microsoft.Extensions.Logging;
using Qz.Infra.Database;
using Qz.Infra.WebApi.Background;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain;
using Ruoyu.Infrastructure.Database;
using Ruoyu.Infrastructure.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Study;

namespace Ruoyu.App.Study.Service.Background;

internal class DailyTask : HeartbeatAction
{
    public DailyTask(ILogger logger) : base(logger)
    {
    }

    protected override string Name => "Daily Task";

    public override bool ShouldExecute()
    {
#if DEBUG
        var now = DateTime.UtcNow;

        return LastExecutionTime == DateTime.MinValue
               || now.Subtract(LastExecutionTime) >= TimeSpan.FromMinutes(10);
#else
        var isNeverExecution = LastExecutionTime == DateTime.MinValue;
        if(isNeverExecution)
        {
            return true;
        }

        var now = DateTime.UtcNow;
        // 判断当前时间是否达到执行的运行时间
        var isExecutionHour = now.AddHours(8).Hour == 2;
        // 检查距离上次执行时间是否超过2小时
        var isMoreThanTwoHoursSinceLastExecution = now.Subtract(LastExecutionTime) >= TimeSpan.FromHours(2);
        
        return isExecutionHour && isMoreThanTwoHoursSinceLastExecution;

#endif
    }

    protected override void DoWork()
    {
        SystemLogService.Add(new SystemLogEntity
        {
            Logger = "Background",
            Message = $"{Name} started"
        });

        var dbEngine = DbContainer.Get<RuoyuDbEngine>();
        //dbEngine.Executor.NonQuery($"DROP TABLE IF EXISTS {VocabularyBookEntryTable.TableName}");
        //dbEngine.Executor.NonQuery($"DROP TABLE IF EXISTS {VocabularyBookTable.TableName}");
        var allStudents = StudentService.All(dbEngine);
        foreach (var student in allStudents)
        {
            try
            {
                //var stuDbEngine = StudentDb.GetIfExist(student.Id);
                //stuDbEngine?.Executor.NonQuery($"ALTER TABLE {MistakeTable.TableName} ADD COLUMN {MistakeTable.Comments} TEXT");
            }
            catch
            {
                // ignore
            }
        }
    }
}