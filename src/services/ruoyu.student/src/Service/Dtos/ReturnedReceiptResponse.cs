namespace Ruoyu.Study.Student.Service.Dtos;

public sealed class ReturnedReceiptResponse
{
    public string OperationId { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public string UploadRecordId { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string PayloadDigest { get; set; } = string.Empty;
    public string DigestVersion { get; } = "returned-payload-v1";
}
