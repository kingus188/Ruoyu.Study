using System.Security.Cryptography;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Admission;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Bindings;

/// <summary>Dispose to clear the owned opaque cookie output. Never serialize backend references as logs.</summary>
public sealed class PortalBindingResult : IDisposable
{
    public PortalBindingOutcome Outcome { get; internal init; }
    public byte[]? Cookie { get; internal init; }
    public DateTime? AbsoluteDeadline { get; internal init; }
    public PortalSlotReceipt? Slot { get; internal init; }
    public PortalRootReference? Root { get; internal init; }
    public void Dispose() { if (Cookie is not null) CryptographicOperations.ZeroMemory(Cookie); }
    public override string ToString() => nameof(PortalBindingResult);
}
