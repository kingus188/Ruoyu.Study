using Qz.Infra.Database.Table;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Question;

public class ImageTable
{
    [DbTableName]
    public const string TableName = "ImageTable";

    [DbPrimaryKeyString]
    public const string Id = "id";

    [DbColumnString]
    public const string QuestionId = "questionId";

    [DbColumnBinary]
    public const string Image = "image";
}
