using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ruoyu.Study.Student.Database.Entities;

/// <summary>
/// Removal tombstone for fully-processed upload records (IKJEY6). Written
/// when RemoveProcessedImages deletes an image_upload_record so that a
/// replayed removal (lost response, caller restart) can be answered with an
/// idempotent success instead of a permanent failure, while a missing record
/// without a tombstone stays distinguishable as an unknown record.
/// </summary>
[Table("upload_record_removal_tombstone")]
public class UploadRecordRemovalTombstoneEntity
{
    [Key]
    [Column("record_id")]
    public Guid RecordId { get; set; }

    [Column("removed_at")]
    public DateTimeOffset RemovedAt { get; set; } = DateTimeOffset.UtcNow;

    [Column("removed_image_count")]
    public int RemovedImageCount { get; set; }
}
