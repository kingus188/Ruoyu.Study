using Qz.Infra.Database.Table;
using Ruoyu.Infrastructure.Study.Database.Tables.Question;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Student;

public static class TaskTable
{
    internal const int ItemIdLength = 10;

    [DbTableName]
    public const string TableName = "TaskTable";

    [DbPrimaryKeyIdentity]
    public const string ItemId = "itemId";

    [DbColumnString]
    public const string TaskId = "taskId";

    [DbColumnString(Length = QuestionTable.IdLength)]
    public const string LibraryId = "libraryId";

    [DbColumnString(AllowEmpty = true, AllowUnicode = true, FixedLength = false, Length = 200)]
    public const string Comments = "comments";

    [DbColumnBinary(AllowEmpty = true)]
    public const string ResultImg = "resultImg";

    [DbColumnString(Length = 3000, AllowUnicode = true, AllowEmpty = true)]
    public const string ResultTxt = "resultTxt";

    [DbColumn(Type = DbType.DateTime, AllowEmpty = true)]
    public const string SubmissionDate = "submissionDate";

    [DbColumn(Type = DbType.Boolean, AllowEmpty = true)]
    public const string IsCorrect = "isCorrect";

    [DbColumn(Type = DbType.DateTime, AllowEmpty = true)]
    public const string GradingDate = "gradingDate";

    [DbColumnString(Length = 3000, AllowUnicode = true, AllowEmpty = true)]
    public const string Feedback = "feeback";

    [DbColumnBinary(AllowEmpty = true)]
    public const string GradingImg = "gradingImg";
}