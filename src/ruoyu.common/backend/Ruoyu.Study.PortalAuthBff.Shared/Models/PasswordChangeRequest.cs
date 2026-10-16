namespace Ruoyu.Study.PortalAuthBff.Shared.Models;

public sealed record PasswordChangeRequest
{
    public string? CurrentPassword { get; init; }
    public string? NewPassword { get; init; }

    public override string ToString() => "PasswordChangeRequest { [REDACTED] }";
}
