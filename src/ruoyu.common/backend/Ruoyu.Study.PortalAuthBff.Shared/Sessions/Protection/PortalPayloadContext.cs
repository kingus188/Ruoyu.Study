namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Protection;

/// <summary>Trusted metadata supplied independently of stored ciphertext. No identity normalization is performed.</summary>
public sealed class PortalPayloadContext
{
    public PortalPayloadPurpose Purpose { get; init; }
    public string Issuer { get; init; } = "";
    public string Subject { get; init; } = "";
    public string RootId { get; init; } = "";
    public string OriginalApplication { get; init; } = "";
    public string AuthenticationEpoch { get; init; } = "";
    public long CredentialVersion { get; init; }
    public string? TransactionId { get; init; }
    public string? TargetApplication { get; init; }
    public string? TargetBindingId { get; init; }
    public long? BindingGeneration { get; init; }

    public override string ToString() => nameof(PortalPayloadContext);
}
