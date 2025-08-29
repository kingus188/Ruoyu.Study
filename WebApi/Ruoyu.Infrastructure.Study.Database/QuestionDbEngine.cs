using Qz.Infra.Database;
using Qz.Infra.Database.Table;
using Ruoyu.Infrastructure.Study.Database.Tables.Question;
using System.Collections.Generic;

namespace Ruoyu.Infrastructure.Study.Database;

public class QuestionDbEngine(DbExecutor executor) : DbEngine(executor, new List<TableDefine>
{
    new(typeof(QuestionTable)),
    new(typeof(QuestionKnowledgeTable)),
});