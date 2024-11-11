using Qz.Infra.Database;
using Qz.Infra.Database.Table;
using Ruoyu.Infrastructure.Database;
using Ruoyu.Infrastructure.Study.Database.Tables.Study;
using System.Collections.Generic;

namespace Ruoyu.Infrastructure.Study.Database;

public class RuoyuStudyDbEngine : RuoyuDbEngine
{
    public RuoyuStudyDbEngine(DbExecutor executor)
        : base(executor, GetTables())
    {
    }

    private static IEnumerable<TableDefine> GetTables()
    {
        return new List<TableDefine>
        {
            new (typeof(ReviewMistakeTable))
        };
    }
}