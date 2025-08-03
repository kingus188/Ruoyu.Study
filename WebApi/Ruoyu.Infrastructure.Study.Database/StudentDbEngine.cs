using Qz.Infra.Database;
using Qz.Infra.Database.Table;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System.Collections.Generic;

namespace Ruoyu.Infrastructure.Study.Database;

public class StudentDbEngine : DbEngine
{
    public StudentDbEngine(DbExecutor executor)
        : base(executor, new List<TableDefine>
        {
            new(typeof(MistakeProcessLogTable)),
            new(typeof(MistakeTable)),
            new(typeof(PracticeStatsTable)),
            new(typeof(TaskInfoTable)),
            new(typeof(TaskPrintCacheTable)),
            new(typeof(TaskTable)),
            new(typeof(TaskUploadCacheTable)),
            new(typeof(VocabularyTable))
        })
    {
    }

    public void UpdateTable()
    {

    }
}