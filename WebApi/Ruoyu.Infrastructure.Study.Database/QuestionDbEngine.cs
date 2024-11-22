using Qz.Infra.Database;
using Qz.Infra.Database.Table;
using Ruoyu.Infrastructure.Study.Database.Tables.Question;
using System.Collections.Generic;

namespace Ruoyu.Infrastructure.Study.Database;

public class QuestionDbEngine : DbEngine
{
    public QuestionDbEngine(DbExecutor executor)
        : base(executor, GetTables())
    {
    }

    private static IEnumerable<TableDefine> GetTables()
    {
        return new List<TableDefine>
        {
            new(typeof(QuestionKnowledgeTable)),
            new(typeof(QuestionTable)),
        };
    }
}