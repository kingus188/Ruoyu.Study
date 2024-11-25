using Qz.Infra.Database.Table;
using Ruoyu.Infrastructure.Study.Database.Tables.Question;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Student;

public static class MistakeTable
{
    internal const int IdLength = 50;

    [DbTableName]
    public const string TableName = "MistakeTable";

    [DbPrimaryKeyString(Length = IdLength)]
    public const string Id = "id";

    [DbColumn(Type = DbType.Int16)]
    public const string Subject = "subject";

    [DbColumn(Type = DbType.Int16)]
    public const string Grade = "grade";

    [DbColumn(Type = DbType.DateTime)]
    public const string Date = "date";

    [DbColumnBinary]
    public const string Source = "source";

    [DbColumnString(AllowEmpty = true, Length = QuestionTable.IdLength)]
    public const string LibId = "libId";

    [DbColumn(Type = DbType.Boolean)]
    public const string ReadyToLib = "readyToLib";

    [DbColumnString(Length = 200, AllowEmpty = true, AllowUnicode = true)]
    public const string Comments = "comments";
}