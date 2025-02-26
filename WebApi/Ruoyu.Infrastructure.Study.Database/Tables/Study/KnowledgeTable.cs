using Qz.Infra.Auth.UserDb.Tables;
using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Study;

public class KnowledgeTable
{
    [DbTableName]
    public const string TableName = "KnowledgeTable";

    [DbPrimaryKeyString]
    public const string Id = "id";

    [DbColumnString(AllowEmpty = true)]
    public const string ParentId = "parentId";

    [DbColumnString(Length = 300, AllowUnicode = true)]
    public const string Name = "name";

    [DbColumnString(Length = 3000, AllowUnicode = true, AllowEmpty = true)]
    public const string Description = "description";

    [DbColumnString(Length = UserTable.IdLength)]
    public const string CreatedBy = "createdBy";

    [DbColumn(Type = DbType.DateTime)]
    public const string CreatedAt = "createdAt";

    [DbColumn(Type = DbType.Boolean)]
    public const string IsReferenced = "isReferenced";

    [DbColumn(Type = DbType.Int16, AllowEmpty = true)]
    public const string Subject = "subject";

    [DbColumn(Type = DbType.Int16, AllowEmpty = true)]
    public const string Grade = "grade";

    [DbColumnString(Length = UserTable.IdLength, AllowEmpty = true)]
    public const string UpdatedBy = "updatedBy";

    [DbColumn(Type = DbType.DateTime, AllowEmpty = true)]
    public const string UpdatedAt = "updatedAt";
}