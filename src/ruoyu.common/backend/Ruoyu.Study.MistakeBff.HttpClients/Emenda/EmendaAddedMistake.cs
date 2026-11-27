namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaAddedMistake(Guid JobId, string StudentId, Guid RequestKey, Guid QuestionId, Guid ItemId, int Subject);
