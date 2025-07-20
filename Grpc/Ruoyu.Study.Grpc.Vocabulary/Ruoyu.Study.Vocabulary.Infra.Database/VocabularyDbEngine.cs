using Qz.Infra.Database;
using Qz.Infra.Database.Table;
using Ruoyu.Study.Vocabulary.Infra.Database.Table;
using System.Collections.Generic;

namespace Ruoyu.Study.Vocabulary.Infra.Database;

public class VocabularyDbEngine(DbExecutor executor) : DbEngine(executor, GetTables())
{
    private static IEnumerable<TableDefine> GetTables()
    {
        return new List<TableDefine>
        {
            //new (typeof(VocabularyBookEntryTable)),
            new (typeof(VocabularyBookTable)),
            //new (typeof(VocabularyMeaningTable)),
            //new (typeof(VocabularyTable))
        };
    }
}