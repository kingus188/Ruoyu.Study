namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Operations;

/// <summary>Non-secret operational receipt. It is not account or browser authentication.</summary>
public sealed class PortalOperationReceipt(byte[] rootId, byte[] operationId, long fence, long credentialVersion)
{
    private readonly byte[] _rootId = rootId.ToArray();
    private readonly byte[] _operationId = operationId.ToArray();
    public byte[] RootId => _rootId.ToArray();
    public byte[] OperationId => _operationId.ToArray();
    public long Fence { get; } = fence;
    public long CredentialVersion { get; } = credentialVersion;
    public override string ToString() => nameof(PortalOperationReceipt);
}
