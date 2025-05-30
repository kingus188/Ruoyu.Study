using Qz.Infra.Database;
using Qz.Infra.Database.Table;
using Ruoyu.Infrastructure.Database;
using Ruoyu.Infrastructure.Study.Database.Tables.Study;
using System.Collections.Generic;

namespace Ruoyu.Infrastructure.Study.Database;

public class StudyDbEngine : RuoyuDbEngine
{
    public StudyDbEngine(DbExecutor executor)
        : base(executor, GetTables())
    {
    }

    private static IEnumerable<TableDefine> GetTables()
    {
        return new List<TableDefine>
        {
            new (typeof(KnowledgeTable)),
            new (typeof(VocabularyBookEntryTable)),
            new (typeof(VocabularyBookTable)),
            new (typeof(VocabularyTable))
        };
    }
}