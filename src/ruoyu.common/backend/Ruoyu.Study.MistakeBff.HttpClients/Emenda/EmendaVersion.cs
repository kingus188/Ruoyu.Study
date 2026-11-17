namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaVersion(int Version, Guid RequestKey, string Actor, string Reason, string Model, DateTimeOffset CreatedAt);
