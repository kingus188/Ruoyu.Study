using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Student;

public static class RedoTaskTable
{
    internal const int IdLength = 10;

    [DbTableName]
    public const string TableName = "RedoTaskTable";

    [DbPrimaryKeyString(Length = IdLength)]
    public const string Id = "id";

    [DbColumnString]
    public const string TaskId = "taskId";

    [DbColumnString]
    public const string LibraryId = "libraryId";

    [DbColumn(Type = DbType.DateTime)]
    public const string AssignedDate = "assignedDate";

    [DbColumnBinary(AllowEmpty = true)]
    public const string ResultImg = "resultImg";

    [DbColumnString(Length = 3000, AllowUnicode = true, AllowEmpty = true)]
    public const string ResultTxt = "resultTxt";

    [DbColumn(Type = DbType.DateTime, AllowEmpty = true)]
    public const string SubmissionDate = "submissionDate";

    [DbColumn(Type = DbType.Boolean, AllowEmpty = true)]
    public const string IsCorrect = "isCorrect";

    [DbColumnString(Length = 3000, AllowUnicode = true, AllowEmpty = true)]
    public const string Feedback = "feeback";

    [DbColumn(Type = DbType.DateTime, AllowEmpty = true)]
    public const string GradingDate = "gradingDate";
}