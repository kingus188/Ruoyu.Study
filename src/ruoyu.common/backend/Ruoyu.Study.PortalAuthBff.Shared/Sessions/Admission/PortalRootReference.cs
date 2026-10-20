namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Admission;

/// <summary>Storage identity only; never browser authentication or a completed login.</summary>
public sealed class PortalRootReference
{
    private readonly byte[] _rootId;
    internal PortalRootReference(byte[] rootId, string issuer, string subject, string epoch, DateTime deadline)
    { _rootId = rootId.ToArray(); Issuer = issuer; Subject = subject; AuthenticationEpoch = epoch; AbsoluteDeadline = deadline; }
    public byte[] RootId => _rootId.ToArray();
    public string Issuer { get; }
    public string Subject { get; }
    public string AuthenticationEpoch { get; }
    public DateTime AbsoluteDeadline { get; }
    public override string ToString() => nameof(PortalRootReference);
}
