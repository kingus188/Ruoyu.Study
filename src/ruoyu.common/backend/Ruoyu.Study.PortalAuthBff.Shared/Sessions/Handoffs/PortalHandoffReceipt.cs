using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Operations;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Handoffs;

/// <summary>Backend-only claim association, never browser authentication or continued source authority.</summary>
public sealed class PortalHandoffReceipt
{
    private readonly byte[] _handle;
    internal PortalHandoffReceipt(byte[] handle, PortalOperationReceipt operation) { _handle = handle.ToArray(); Operation = operation; }
    public byte[] HandleDigest => _handle.ToArray();
    public PortalOperationReceipt Operation { get; }
    public override string ToString() => nameof(PortalHandoffReceipt);
}
