namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Bindings;

/// <summary>Backend snapshot only; not authority to commit a later write without rechecking.</summary>
public sealed class PortalSlotReceipt
{
    private readonly byte[] _context;
    private readonly byte[]? _binding;
    internal PortalSlotReceipt(byte[] context, PortalKind portal, long generation, byte[]? binding)
    { _context = context.ToArray(); Portal = portal; Generation = generation; _binding = binding?.ToArray(); }
    public byte[] ContextDigest => _context.ToArray();
    public byte[]? BindingDigest => _binding?.ToArray();
    public PortalKind Portal { get; }
    public long Generation { get; }
    public override string ToString() => nameof(PortalSlotReceipt);
}
