using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Bindings;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

/// <summary>Stable slot carrying only the current binding; no historical binding collection.</summary>
public sealed class PortalSlot
{
    public byte[] ContextDigest { get; set; } = [];
    public PortalKind Portal { get; set; }
    public long Generation { get; set; }
    public PortalSlotStatus Status { get; set; }
    public byte[]? BindingDigest { get; set; }
    public byte[]? RootId { get; set; }
    public string? Issuer { get; set; }
    public string? Subject { get; set; }
    public string? AuthenticationEpoch { get; set; }
    public DateTime? AbsoluteDeadline { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public override string ToString() => nameof(PortalSlot);
}
