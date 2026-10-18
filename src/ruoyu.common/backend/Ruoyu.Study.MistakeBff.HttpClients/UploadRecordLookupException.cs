namespace Ruoyu.Study.MistakeBff.HttpClients;

/// <summary>A record lookup failed without establishing presence or absence.</summary>
public sealed class UploadRecordLookupException : Exception
{
    public UploadRecordLookupException() : base("Student upload record lookup is unavailable.") { }
}
