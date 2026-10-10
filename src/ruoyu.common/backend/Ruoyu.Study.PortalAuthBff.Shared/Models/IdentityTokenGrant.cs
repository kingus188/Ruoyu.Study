namespace Ruoyu.Study.PortalAuthBff.Shared.Models;

/// <summary>Supported grant types for the SignaCore token endpoint.</summary>
public enum IdentityTokenGrant
{
    Sms,
    RefreshToken,
    Password
}
