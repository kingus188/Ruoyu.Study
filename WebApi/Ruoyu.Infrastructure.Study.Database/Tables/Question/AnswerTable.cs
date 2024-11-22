using Qz.Infra.Database.Table;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Question;

public class AnswerTable
{
    [DbTableName]
    public const string TableName = "AnswerTable";

    [DbPrimaryKeyString]
    public const string Id = "id";

    [DbColumnString]
    public const string QuestionId = "questionId";

    [DbColumnBinary(AllowEmpty = true)]
    public const string Picture = "picture";

    [DbColumnString(Length = 3000, AllowUnicode = true, AllowEmpty = true)]
    public const string Content = "content";
}