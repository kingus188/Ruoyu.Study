using Qz.Infra.Database.Table;
using Ruoyu.Infrastructure.Database.Tables;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Study;

public class ReviewMistakeTable
{
    [DbTableName]
    public const string TableName = "ReviewMistakeTable";

    [DbPrimaryKeyString]
    public const string Id = "id";

    [DbColumnString(FixedLength = true, Length = StudentTable.IdLength)]
    public const string StudentId = "stuId";

    [DbColumnString]
    public const string MistakeId = "mistakeId";

    [DbColumn(Type = DbType.Int16)]
    public const string Subject = "subject";
}