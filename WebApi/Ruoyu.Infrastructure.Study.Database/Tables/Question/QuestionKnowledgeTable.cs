using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Question;

public static class QuestionKnowledgeTable
{
    [DbTableName]
    public const string TableName = "QuestionKnowledgeTable";

    [DbPrimaryKeyString]
    public const string Id = "id";

    [DbColumnString]
    public const string QuestionId = "questionId";

    [DbColumnString]
    public const string KnowledgeId = "knowledgeId";

    [DbColumn(Type = DbType.Double)]
    public const string Weight = "weight";
}