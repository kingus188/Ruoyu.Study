using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Student;

public static class MistakeProcessLogTable
{
    [DbTableName]
    public const string TableName = "MistakeProcessLogTable";

    [DbPrimaryKeyString]
    public const string Id = "id";

    [DbColumnString(Length = MistakeTable.IdLength)]
    public const string MistakeId = "mistakeId";

    [DbColumn(Type = DbType.DateTime)]
    public const string Date = "date";

    [DbColumnBinary]
    public const string Image = "image";

    [DbColumn(Type = DbType.Int16)]
    public const string Action = "action";

    [DbColumn(Type = DbType.Boolean)]
    public const string Pass = "pass";

    [DbColumnString(AllowEmpty = true, Length = 200, AllowUnicode = true)]
    public const string Comments = "comments";
}