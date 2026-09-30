using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ruoyu.Study.Student.Database.Entities;

/// <summary>
/// Idempotency record for returned-upload creation (IKJEY4). One row per
/// caller-supplied operationId: stores the canonical payload digest so a
/// replay returns the original record and a mismatched payload is rejected
/// with 409 instead of creating a second returned record.
/// </summary>
[Table("returned_record_operation")]
public class ReturnedRecordOperationEntity
{
    [Key]
    [Column("operation_id")]
    [Required]
    [MaxLength(128)]
    public string OperationId { get; set; } = string.Empty;

    [Column("student_id")]
    [Required]
    [MaxLength(36)]
    public string StudentId { get; set; } = string.Empty;

    [Column("payload_digest")]
    [Required]
    [MaxLength(64)]
    public string PayloadDigest { get; set; } = string.Empty;

    [Column("upload_record_id")]
    public Guid UploadRecordId { get; set; }

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
