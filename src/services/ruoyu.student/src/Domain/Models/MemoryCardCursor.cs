namespace Ruoyu.Study.Student.Domain.Models;

public sealed record MemoryCardCursor(DateTimeOffset DueAt, string WordKey, string MeaningKey);
