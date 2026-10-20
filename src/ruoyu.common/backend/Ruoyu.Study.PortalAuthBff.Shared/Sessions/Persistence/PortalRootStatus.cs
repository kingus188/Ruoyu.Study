namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

/// <summary>Stable stored values; this enum does not authorize transitions.</summary>
public enum PortalRootStatus { Active = 1, Unusable = 2, Revoked = 3 }
