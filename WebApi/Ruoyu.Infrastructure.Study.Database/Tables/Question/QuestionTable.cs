using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Question;

public static class QuestionTable
{
    [DbTableName]
    public const string TableName = "QuestionTable";

    [DbPrimaryKeyString]
    public const string Id = "id";

    [DbColumn(Type = DbType.DateTime)]
    public const string Date = "date";

    [DbColumnBinary]
    public const string Picture = "picture";

    [DbColumn(Type = DbType.Int16)]
    public const string Level = "level";

    [DbColumn(Type = DbType.Int16)]
    public const string Grade = "grade";

    [DbColumnString(AllowEmpty = true)]
    public const string KnowledgeId = "knowledgeId";

    [DbColumnString(Length = 2000, AllowUnicode = true, AllowEmpty = true)]
    public const string Content = "content";

    [DbColumnBinary]
    public const string Image1 = "image1";
    [DbColumnBinary]
    public const string Image2 = "image2";
    [DbColumnBinary]
    public const string Image3 = "image3";

    [DbColumn(Type = DbType.Int16)]
    public const string Width = "width";
    [DbColumn(Type = DbType.Int16)]
    public const string Height = "height";
}