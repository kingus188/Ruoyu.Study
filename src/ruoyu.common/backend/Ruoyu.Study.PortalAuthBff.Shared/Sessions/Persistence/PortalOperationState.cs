namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

public enum PortalOperationState { Prepared = 1, MayHaveSent = 2, Aborted = 3, Succeeded = 4, Failed = 5, Unsafe = 6, Revoked = 7 }
