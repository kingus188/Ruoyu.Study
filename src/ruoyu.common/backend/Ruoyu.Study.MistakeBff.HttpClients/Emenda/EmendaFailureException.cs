namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed class EmendaFailureException : Exception
{
    public int StatusCode { get; }
    public string ErrorCode { get; }
    public string PublicMessage => "Emenda request could not be completed.";

    public EmendaFailureException(int statusCode, string errorCode) : base("Emenda request could not be completed.")
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
    }
}
