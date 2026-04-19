using System;

namespace Ruoyu.Study.Student.Domain.Models;

public class StudentVocabularyModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string StudentId { get; set; } = string.Empty;
    public string BookId { get; set; } = string.Empty;
    public string WordId { get; set; } = string.Empty;
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
    public DateTime NextReview { get; set; }
    public int ReviewCount { get; set; }
    public int CorrectCount { get; set; }
    public DateTime? LastReview { get; set; }
    public int MasteryLevel { get; set; }
}
