namespace Ruoyu.Study.Common.StorageReferences;

public sealed class StorageReferenceSnapshot
{
    public Guid SnapshotId { get; set; }
    public string Requester { get; set; } = "";
    public string Provider { get; set; } = "";
    public string Version { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public string Coverage { get; set; } = "";
    public string Keys { get; set; } = "[]";
    public int EntryCount { get; set; }
    public string Sha256 { get; set; } = "";
}
