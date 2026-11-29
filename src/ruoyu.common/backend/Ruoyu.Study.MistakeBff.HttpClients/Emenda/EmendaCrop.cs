namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaCrop(string Path, int Width, int Height, Guid SourceId, EmendaRegion Region, long Length, string Sha256)
{
    public EmendaDisplayLinks? Links { get; init; }
}
