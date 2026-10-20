using System.Security.Cryptography;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Operations;

/// <summary>Dispose the successful send result after one provider request to clear its owned buffer.</summary>
public sealed class PortalOperationResult : IDisposable
{
    public PortalOperationOutcome Outcome { get; internal init; }
    public PortalOperationReceipt? Receipt { get; internal init; }
    public PortalOperationState? State { get; internal init; }
    public long? ResultVersion { get; internal init; }
    public byte[]? Refresh { get; internal init; }
    public void Dispose() { if (Refresh is not null) CryptographicOperations.ZeroMemory(Refresh); }
    public override string ToString() => nameof(PortalOperationResult);
}
