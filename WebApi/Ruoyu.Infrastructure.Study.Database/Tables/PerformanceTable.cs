using Qz.Infra.Auth.UserDb.Tables;
using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables;

public static class PerformanceTable
{
    [DbTableName]
    public const string TableName = "PerformanceTable";

    [DbColumn(Type = DbType.String, FixedLength = true, Length = UserTable.UserIdLength)]
    public const string StudentId = "studentId";

    [DbColumn(Type = DbType.DateTime)]
    public const string Date = "date";

    [DbColumn(Type = DbType.String)]
    public const string QuestionId = "questionId";

    [DbColumn(Type = DbType.Binary)]
    public const string Answer = "answer";

    [DbColumn(Type = DbType.Boolean)]
    public const string Correct = "correct";
}