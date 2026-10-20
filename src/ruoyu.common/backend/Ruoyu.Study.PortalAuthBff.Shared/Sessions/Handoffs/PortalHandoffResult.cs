using System.Security.Cryptography;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Handoffs;

/// <summary>Dispose all owned raw outputs. Never serialize receipts or result objects into diagnostics.</summary>
public sealed class PortalHandoffResult : IDisposable
{
    public PortalHandoffOutcome Outcome { get; internal init; }
    public byte[]? Handle { get; internal init; }
    public byte[]? BindingCookie { get; internal init; }
    public byte[]? CompletionCookie { get; internal init; }
    public byte[]? Payload { get; internal init; }
    public PortalHandoffReceipt? Claim { get; internal init; }
    public DateTime? Deadline { get; internal init; }
    internal bool Commit { get; init; }
    internal DateTime? CommitDeadline { get; init; }
    public void Dispose()
    {
        foreach (var buffer in new[] { Handle, BindingCookie, CompletionCookie, Payload })
            if (buffer is not null) CryptographicOperations.ZeroMemory(buffer);
    }
    public override string ToString() => nameof(PortalHandoffResult);
}
