using Microsoft.Extensions.Logging;
using Qz.Infra.Auth.WebApi.Background;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using Ruoyu.Infrastructure.Study.Tools;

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

        var allMistake = MistakeService.AllUnarchivedMistake(StudentDb.GetIfExist);
        if (allMistake.Count < 1)
        {
            return;
        }

        foreach (var item in allMistake)
        {
            var studentDb = StudentDb.Get(item.Key);
            studentDb.Executor.Execute(con =>
            {
                foreach (var data in item.Value)
                {
                    var mistake = studentDb.Select<MistakeEntity>(data.Id, con).FirstOrDefault();
                    if (mistake == null)
                    { continue; }

                    if (mistake.Source == null
                        || mistake.Source.Length < 1
                        || mistake.Grade <= 0
                        || mistake.Subject <= 0)
                    {
                        studentDb.SetMistakeStatus(mistake.Id, false, "请检查图片/年级/科目", con);
                        continue;
                    }

                    var res1 = TextIn.HandWrittenErase(mistake.Source);
                    var picByteData1 = ImageTool.FromBase64(res1.Result.Image);
                    var res2 = TextIn.Enhance(picByteData1);
                    var picByteData2 = ImageTool.FromBase64(res2.Result.Images[0].Image);

                    // 因为不同数据库，这里无法共享链接
                    var questionDb = QuestionLibraryDb.GetQuestionDb(mistake.Subject, mistake.Grade);
                    var question = QuestionService.Add(questionDb, picByteData2);

                    var input = new InputValues();
                    input.Add(MistakeTable.LibId, question.Id);
                    var where = new WhereConditions();
                    where.Add(MistakeTable.Id, mistake.Id);
                    studentDb.Update(MistakeTable.TableName, input, where, con);
                }
            });
        }
    }
}