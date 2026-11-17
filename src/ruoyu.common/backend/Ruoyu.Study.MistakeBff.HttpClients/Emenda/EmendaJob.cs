namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaJob(Guid Id, string StudentId, int Grade, string Status, int Version, int Attempt, string? ErrorCode, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, List<EmendaSource> Sources, List<EmendaQuestionView> Questions, List<EmendaVersion> Versions);
