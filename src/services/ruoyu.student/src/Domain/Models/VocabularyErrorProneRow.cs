namespace Ruoyu.Study.Student.Domain.Models;

// Internal query projection. Private answer identifiers never enter response models.
public sealed record VocabularyErrorProneRow(string WordKey, string MeaningKey, double? Stability,
    long AttemptCount, long ErrorCount, long EnglishAttempts, long EnglishErrors,
    long ChineseAttempts, long ChineseErrors, long FillAttempts, long FillErrors, DateTimeOffset? LastAnsweredAt,
    long RecordedForgetCount, VocabularyHistoryCoverage Coverage,
    int? SnapshotDirection, string? Prompt, string? OptionsSnapshot, Guid? CorrectOptionId, string? AnswerWord,
    long PartOfSpeechAttempts = 0, long PartOfSpeechErrors = 0);
