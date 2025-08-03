using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Student;

public static class VocabularyTable
{
    [DbTableName]
    public const string TableName = "VocabularyTable";

    [DbPrimaryKeyString(Length = 36)]
    public const string Id = "id";

    [DbColumnString(Length = 36)]  // 单词书
    public const string BookId = "bookId";

    [DbColumnString(Length = 36)]  // 单词
    public const string WordId = "wordId";

    [DbColumn(Type = DbType.DateTime)]
    public const string AddedAt = "addedAt";

    [DbColumn(Type = DbType.DateTime)]
    public const string NextReview = "nextReview";

    [DbColumn(Type = DbType.Int32)]
    public const string ReviewCount = "reviewCount";

    [DbColumn(Type = DbType.Int32)]
    public const string CorrectCount = "correctCount";

    [DbColumn(Type = DbType.DateTime, AllowEmpty = true)]
    public const string LastReview = "lastReview";
}