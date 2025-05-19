using Qz.Infra.Database.Table;
using Ruoyu.Infrastructure.Study.Database.Tables.Question;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Student;

public static class PracticeStatsTable
{
    [DbTableName]
    public const string TableName = "PracticeStatsTable";

    [DbColumnString(Length = QuestionTable.IdLength)]
    public const string LibraryId = "libraryId";

    [DbColumn(Type = DbType.Int32)]
    public const string TotalAttempts = "totalAttempts";

    [DbColumn(Type = DbType.Int32)]
    public const string TotalCorrect = "totalCorrect";

    [DbColumn(Type = DbType.DateTime)]
    public const string LastUpdate = "lastUpdate";
}