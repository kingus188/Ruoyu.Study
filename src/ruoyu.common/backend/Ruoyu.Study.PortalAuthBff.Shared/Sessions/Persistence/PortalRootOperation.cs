namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

/// <summary>One retained marker per root; no provider payload or account copy.</summary>
public sealed class PortalRootOperation
{
    public byte[] RootId { get; set; } = [];
    public byte[] OperationId { get; set; } = [];
    public long Fence { get; set; }
    public string TargetApplication { get; set; } = "";
    public long CredentialVersion { get; set; }
    public PortalOperationState State { get; set; }
    public long? ResultVersion { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime RecoveryDeadline { get; set; }
    public override string ToString() => nameof(PortalRootOperation);
}
