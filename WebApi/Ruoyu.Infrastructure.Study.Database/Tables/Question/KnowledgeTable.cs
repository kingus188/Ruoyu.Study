using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Question;

public static class KnowledgeTable
{
    [DbTableName]
    public const string TableName = "KnowledgeTable";

    [DbPrimaryKeyString]
    public const string Id = "id";

    [DbColumnString]
    public const string ParentId = "parentId";

    [DbColumn(Type = DbType.DateTime)]
    public const string Date = "date";
}