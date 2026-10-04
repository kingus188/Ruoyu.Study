namespace Ruoyu.Study.Common.StorageReferences;

public sealed class StorageReferenceException(string errorKind, int statusCode) : Exception("Reference request rejected.")
{
    public string ErrorKind { get; } = errorKind;
    public int StatusCode { get; } = statusCode;
}
