namespace Ruoyu.Study.Student.Domain.Models;

public class ReturnedRecordOperationModel
{
    public string OperationId { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public string PayloadDigest { get; set; } = string.Empty;
    public Guid UploadRecordId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Terminal-state summary returned by the read-back query for a returned
/// record operation: the stored operation plus the created record when it
/// still exists (the record may have been deleted afterwards by business
/// flows, which does not invalidate the operation).
/// </summary>
public class ReturnedRecordOperationSummary
{
    public string OperationId { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public Guid UploadRecordId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public ImageUploadRecordModel? Record { get; set; }
}
