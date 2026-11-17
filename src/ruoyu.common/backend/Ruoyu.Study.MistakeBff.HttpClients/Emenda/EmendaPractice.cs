namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaPractice(Guid Id, Guid MistakeItemId, string StudentId, DateTimeOffset PracticeDate, List<string> ImagePaths, string StudentAnswer, bool IsCorrect, string Comments);
