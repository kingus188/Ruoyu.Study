namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

public sealed class PortalBrowserContext
{
    public byte[] Digest { get; set; } = [];
    public bool Established { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime AbsoluteDeadline { get; set; }
    public override string ToString() => nameof(PortalBrowserContext);
}
