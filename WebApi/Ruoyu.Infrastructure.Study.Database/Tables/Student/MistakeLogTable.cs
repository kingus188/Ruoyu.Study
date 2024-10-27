using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Student;

public static class MistakeLogTable
{
    [DbTableName]
    public const string TableName = "MistakeTable";

    [DbColumnString]
    public const string MistakeId = "mistakeId";

    [DbColumnBinary]
    public const string Source = "source";

    [DbColumn(Type = DbType.DateTime)]
    public const string Date = "date";

    [DbColumn(Type = DbType.Int16)]
    public const string Score = "score";
}