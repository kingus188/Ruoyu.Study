namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

public sealed class EmendaResourceException(int statusCode, string errorCode) : Exception("Emenda resource access failed.")
{
    public int StatusCode { get; } = statusCode;
    public string ErrorCode { get; } = errorCode;
}
