using Qz.Infra.Database;
using Qz.Infra.Database.Table;
using Ruoyu.Study.Library.Infra.Database.Table;
using System.Collections.Generic;

namespace Ruoyu.Study.Library.Infra.Database;

public class QuestionDbEngine(DbExecutor executor) : DbEngine(executor, new List<TableDefine>
{
    new(typeof(QuestionTable)),
    new(typeof(QuestionKnowledgeTable)),
});
