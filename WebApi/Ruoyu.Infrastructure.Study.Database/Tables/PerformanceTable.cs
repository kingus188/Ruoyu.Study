using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables;

public static class PerformanceTable
{
    [DbTableName]
    public const string TableName = "PerformanceTable";

    [DbPrimaryKeyString] 
    public const string Id = "id";

    [DbColumn(Type = DbType.Int16)] 
    public const string Subject = "subject";

    [DbColumn(Type = DbType.DateTime)]
    public const string Date = "date";

    [DbColumnBinary]
    public const string Answer = "answer";

    [DbColumn(Type = DbType.Boolean)]
    public const string Correct = "correct";

    [DbColumnString(AllowEmpty = true)]
    public const string QuestionId = "questionId";
}