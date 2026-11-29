namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaSource(Guid Id, string Path, string ContentType, long Length, string Sha256, int Width, int Height, int? Orientation)
{
    public EmendaDisplayLinks? Links { get; init; }
}
