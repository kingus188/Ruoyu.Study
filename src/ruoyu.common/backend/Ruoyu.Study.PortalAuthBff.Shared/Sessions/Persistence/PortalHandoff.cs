using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Bindings;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

/// <summary>One retained handoff and optional one-time encrypted completion. No raw cookie or response.</summary>
public sealed class PortalHandoff
{
    public byte[] HandleDigest { get; set; } = [];
    public byte[] ContextDigest { get; set; } = [];
    public PortalKind SourcePortal { get; set; }
    public byte[] SourceBindingDigest { get; set; } = [];
    public long SourceGeneration { get; set; }
    public byte[] RootId { get; set; } = [];
    public string Issuer { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string AuthenticationEpoch { get; set; } = string.Empty;
    public PortalKind TargetPortal { get; set; }
    public string TargetApplication { get; set; } = string.Empty;
    public DateTime SourceDeadline { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime HandleDeadline { get; set; }
    public PortalHandoffState State { get; set; }
    public long? TargetGeneration { get; set; }
    public byte[]? TargetBindingDigest { get; set; }
    public byte[]? OperationId { get; set; }
    public long? OperationFence { get; set; }
    public long? CredentialVersion { get; set; }
    public byte[]? NewBindingDigest { get; set; }
    public long? NewGeneration { get; set; }
    public byte[]? CompletionDigest { get; set; }
    public byte[]? CompletionEnvelope { get; set; }
    public long? ProtectionVersion { get; set; }
    public DateTime? SessionDeadline { get; set; }
    public DateTime? CompletionDeadline { get; set; }
    public DateTime? CompletedAt { get; set; }
    public bool Consumed { get; set; }
    public override string ToString() => nameof(PortalHandoff);
}
