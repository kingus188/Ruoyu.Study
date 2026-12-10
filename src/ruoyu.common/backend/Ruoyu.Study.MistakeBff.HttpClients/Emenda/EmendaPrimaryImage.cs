namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaPrimaryImage(string Path, int Width, int Height, long Length, string Sha256, EmendaDisplayLinks Links);
