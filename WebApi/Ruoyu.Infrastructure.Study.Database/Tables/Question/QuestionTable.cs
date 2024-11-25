using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Question;

public static class QuestionTable
{
    internal const int IdLength = 50;

    [DbTableName]
    public const string TableName = "QuestionTable";

    [DbPrimaryKeyString(Length = IdLength)]
    public const string Id = "id";

    [DbColumn(Type = DbType.DateTime)]
    public const string CreatedAt = "createdAt";

    [DbColumn(Type = DbType.DateTime)]
    public const string UpdatedAt = "updateAt";

    [DbColumn(Type = DbType.Int16)]
    public const string Level = "level";

    [DbColumn(Type = DbType.Int16)]
    public const string Type = "type";

    [DbColumn(Type = DbType.Int16)]
    public const string Width = "width";

    [DbColumn(Type = DbType.Int16)]
    public const string Height = "height";

    [DbColumnBinary(AllowEmpty = true)]
    public const string Picture = "picture";

    [DbColumnString(Length = 3000, AllowUnicode = true, AllowEmpty = true)]
    public const string Content = "content";
}