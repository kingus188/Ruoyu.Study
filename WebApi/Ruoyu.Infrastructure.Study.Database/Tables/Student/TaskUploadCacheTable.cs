using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Student;

public class TaskUploadCacheTable
{
    [DbTableName]
    public const string TableName = "TaskUploadCacheTable";

    [DbPrimaryKey(Type = DbType.Int32)]
    public const string Id = "id";

    [DbColumnString(Length = TaskTable.ItemIdLength)]
    public const string TaskItemId = "taskItemId";

    [DbColumnBinary]
    public const string UploadImage = "uploadImage";
}