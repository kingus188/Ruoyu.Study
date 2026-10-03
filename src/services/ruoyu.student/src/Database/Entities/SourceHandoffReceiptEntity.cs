using System.ComponentModel.DataAnnotations.Schema;
namespace Ruoyu.Study.Student.Database.Entities;

[Table("source_handoff_receipt")]
public sealed class SourceHandoffReceiptEntity
{
    [Column("receipt_id")] public Guid ReceiptId { get; set; }
    [Column("snapshot_id")] public Guid SnapshotId { get; set; }
    [Column("source_upload_id")] public Guid SourceUploadId { get; set; }
    [Column("content_revision")] public Guid ContentRevision { get; set; }
    [Column("operation_id")] public string OperationId { get; set; } = "";
    [Column("student_id")] public string StudentId { get; set; } = "";
    [Column("groups_digest")] public string GroupsDigest { get; set; } = "";
    [Column("payload_canonical")] public string PayloadCanonical { get; set; } = "";
    [Column("payload_digest")] public string PayloadDigest { get; set; } = "";
    [Column("targets")] public string Targets { get; set; } = "";
    [Column("target_keys")] public string[] TargetKeys { get; set; } = [];
    [Column("committed_at")] public DateTimeOffset CommittedAt { get; set; }
    [Column("record_deleted")] public bool RecordDeleted { get; set; }
    [Column("remaining_image_count")] public int RemainingImageCount { get; set; }
    [Column("resulting_content_revision")] public Guid? ResultingContentRevision { get; set; }
}
