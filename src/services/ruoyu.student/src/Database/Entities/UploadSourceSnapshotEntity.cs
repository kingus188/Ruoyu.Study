using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ruoyu.Study.Student.Database.Entities;

[Table("upload_source_snapshot")]
public sealed class UploadSourceSnapshotEntity
{
    [Key, Column("snapshot_id")] public Guid SnapshotId { get; set; }
    [Column("source_upload_id")] public Guid SourceUploadId { get; set; }
    [Column("content_revision")] public Guid ContentRevision { get; set; }
    [Column("manifest")] public string Manifest { get; set; } = string.Empty;
    [Column("object_keys")] public string[] ObjectKeys { get; set; } = [];
    [Column("acquired_at")] public DateTimeOffset AcquiredAt { get; set; }
    [Column("acquired_by")] public string AcquiredBy { get; set; } = string.Empty;
}
