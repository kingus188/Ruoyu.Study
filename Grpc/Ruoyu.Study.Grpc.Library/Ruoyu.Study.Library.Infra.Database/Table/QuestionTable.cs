using Qz.Infra.Auth.UserDb.Tables;
using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Study.Library.Infra.Database.Table;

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
    public const string UpdatedAt = "updatedAt";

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
    [DbColumnString(AllowEmpty = true, Length = 50)]
    public const string StudentId = "studentId";

    /// <summary>
    /// Related mistake
    /// </summary>
    [DbColumnString(AllowEmpty = true, Length = 50)]
    public const string MistakeId = "mistakeId";

    /// <summary>
    /// Subject (1=语文, 2=数学, 3=英语, 4=物理, 5=化学, 6=生物, 7=历史, 8=地理, 9=政治)
    /// </summary>
    [DbColumn(Type = DbType.Int16)]
    public const string Subject = "subject";

    /// <summary>
    /// Grade (1-12)
    /// </summary>
    [DbColumn(Type = DbType.Int16)]
    public const string Grade = "grade";
}
