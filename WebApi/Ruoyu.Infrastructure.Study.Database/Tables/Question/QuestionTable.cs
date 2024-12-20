using Qz.Infra.Auth.UserDb.Tables;
using Qz.Infra.Database.Table;
using Ruoyu.Infrastructure.Database.Tables;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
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

    [DbColumnString(AllowEmpty = true, Length = 3000, AllowUnicode = true)]
    public const string Content = "content";

    /// <summary>
    /// Commit by which user
    /// </summary>
    [DbColumnString(AllowEmpty = true, Length = UserTable.IdLength)]
    public const string UserId = "userId";

    /// <summary>
    /// Belong to which student
    /// </summary>
    [DbColumnString(AllowEmpty = true, Length = StudentTable.IdLength)]
    public const string StudentId = "studentId";

    /// <summary>
    /// Related mistake
    /// </summary>
    [DbColumnString(AllowEmpty = true, Length = MistakeTable.IdLength)]
    public const string MistakeId = "mistakeId";
}