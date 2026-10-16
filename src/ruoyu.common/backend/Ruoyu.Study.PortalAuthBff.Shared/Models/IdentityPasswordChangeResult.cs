namespace Ruoyu.Study.PortalAuthBff.Shared.Models;

public enum IdentityPasswordChangeResult
{
    Unavailable,
    Changed,
    CurrentPasswordIncorrect,
    NewPasswordWeak,
    SessionExpired
}
