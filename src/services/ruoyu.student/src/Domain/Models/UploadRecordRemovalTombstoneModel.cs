namespace Ruoyu.Study.Student.Domain.Models;

public class UploadRecordRemovalTombstoneModel
{
    public Guid RecordId { get; set; }
    public DateTimeOffset RemovedAt { get; set; } = DateTimeOffset.UtcNow;
    public int RemovedImageCount { get; set; }
}
