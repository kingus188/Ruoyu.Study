using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Student;

public static class VocabularyDailyTable
{
    [DbTableName]
    public const string TableName = "VocabularyDailyTable";

    [DbPrimaryKeyString(Length = 36)]
    public const string Id = "Id";

    [DbColumnString(Length = 36)]
    public const string BookId = "bookId";

    [DbColumnString(Length = 10)]
    public const string Date = "date";

    [DbColumn(Type = DbType.Int32)]
    public const string ReviewCount = "reviewCount";

    [DbColumn(Type = DbType.Int32)]
    public const string CorrectCount = "correctCount";
}