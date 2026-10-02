namespace Ruoyu.Study.Student.Domain.Services;

public sealed class SourceSnapshotException : Exception
{
    public string ErrorKind { get; }
    public int StatusCode { get; }
    public SourceSnapshotException(string errorKind, int statusCode) : base(errorKind)
    { ErrorKind = errorKind; StatusCode = statusCode; }
}
