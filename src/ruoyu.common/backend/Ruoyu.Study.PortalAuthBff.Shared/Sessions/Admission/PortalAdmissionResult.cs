namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Admission;

public sealed class PortalAdmissionResult
{
    public PortalAdmissionOutcome Outcome { get; internal init; }
    public PortalRootReference? Root { get; internal init; }
    public override string ToString() => nameof(PortalAdmissionResult);
}
