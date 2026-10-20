namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Admission;

/// <summary>All retained rows count. Deploy the same reviewed limits on every admission writer.</summary>
public sealed class PortalRootLimits
{
    public int PerBrowser { get; init; } = 9;
    public int PerAccount { get; init; } = 20;
    public int Global { get; init; } = 10_000;
    internal bool Valid => PerBrowser > 0 && PerAccount > 0 && Global > 0 && PerBrowser <= Global && PerAccount <= Global;
    public override string ToString() => nameof(PortalRootLimits);
}
