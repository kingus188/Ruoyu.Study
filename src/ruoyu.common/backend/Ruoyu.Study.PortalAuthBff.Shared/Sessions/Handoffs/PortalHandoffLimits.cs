namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Handoffs;

public sealed class PortalHandoffLimits
{
    public int PerBrowser { get; init; } = 9;
    public int PerAccount { get; init; } = 20;
    public int Global { get; init; } = 10000;
    internal bool Valid => PerBrowser > 0 && PerAccount > 0 && Global > 0 && PerBrowser <= Global && PerAccount <= Global;
    public override string ToString() => nameof(PortalHandoffLimits);
}
