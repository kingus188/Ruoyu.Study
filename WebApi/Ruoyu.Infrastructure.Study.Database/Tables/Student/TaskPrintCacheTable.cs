using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Student;

public static class TaskPrintCacheTable
{
    [DbTableName]
    public const string TableName = "TaskPrintCacheTable";

    [DbColumnString]
    public const string TaskId = "taskId";

    [DbColumn(Type = DbType.DateTime)]
    public const string Date = "date";

    [DbColumnBinary]
    public const string Image = "image";

    [DbColumn(Type = DbType.Int16)]
    public const string Sort = "sort";
}