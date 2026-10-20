namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

/// <summary>Storage representation only. Callers must establish provenance, protection and operation fencing.</summary>
public sealed class PortalRoot
{
    public byte[] Id { get; set; } = [];
    public byte[] BrowserContextDigest { get; set; } = [];
    public string Issuer { get; set; } = "";
    public string Subject { get; set; } = "";
    public string OriginalApplication { get; set; } = "";
    public string AuthenticationEpoch { get; set; } = "";
    public long CredentialVersion { get; set; }
    public byte[]? RefreshEnvelope { get; set; }
    public PortalRootStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime AbsoluteDeadline { get; set; }
    public DateTime UpdatedAt { get; set; }

    public override string ToString() => nameof(PortalRoot);
}
