namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Bindings;

/// <summary>All retained contexts and slots count; use identical limits on every writer.</summary>
public sealed class PortalBindingLimits
{
    public int Contexts { get; init; } = 10_000;
    public int Slots { get; init; } = 30_000;
    internal bool Valid => Contexts > 0 && Slots >= 3 && (long)Slots >= 3L * Contexts;
    public override string ToString() => nameof(PortalBindingLimits);
}
