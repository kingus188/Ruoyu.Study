using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Student;

[MapTable(Name = TaskUploadCacheTable.TableName)]
public class TaskUploadCacheEntity
{
    [MapColumn(Name = TaskUploadCacheTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = TaskUploadCacheTable.TaskItemId)]
    public string TaskItemId { get; set; }

    [MapColumn(Name = TaskUploadCacheTable.UploadImage)]
    public byte[] UploadImage { get; set; }
}