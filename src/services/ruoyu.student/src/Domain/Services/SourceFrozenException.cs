namespace Ruoyu.Study.Student.Domain.Services;

public sealed class SourceFrozenException : Exception
{
    public SourceFrozenException() : base("source_frozen") { }
}
