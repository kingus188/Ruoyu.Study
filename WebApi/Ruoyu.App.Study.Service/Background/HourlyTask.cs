using Microsoft.Extensions.Logging;
using Qz.Infra.Database;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Database;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Entity.Study;

namespace Ruoyu.App.Study.Service.Background;

internal class HourlyTask : BackgroundTaskBase
{
    public HourlyTask(ILogger logger) : base(logger)
    {
    }

    protected override string TaskName()
    {
        return "HourlyTask";
    }

    protected override bool ShouldExecute(DateTime lastExecutionTime)
    {
        var now = DateTime.UtcNow;

        return lastExecutionTime == DateTime.MinValue
            || now.Subtract(lastExecutionTime) >= TimeSpan.FromMinutes(50);
    }

    protected override void DoWork()
    {
        var ruoyuDb = DbContainer.Get<RuoyuDbEngine>();
        var students = ruoyuDb.GetAllStudents();

        // 查找所有学生未同步到题库的错题
        var allMistake = new Dictionary<string, List<MistakeEntity>>();
        foreach( var student in students )
        {
            if(!StudentDb.Exist(student.Id))
            {
                continue;
            }

            var stuDb = StudentDb.Get(student.Id);
            var mistakes = MistakeService.GetAllUnarchivedMistake(stuDb);
            if(mistakes is { Count: > 0 })
            {
                allMistake[student.Id] = mistakes;
            }
        }

        if(allMistake.Count < 1)
        {
            return;
        }

        var studyDb = DbContainer.Get<RuoyuStudyDbEngine>();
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