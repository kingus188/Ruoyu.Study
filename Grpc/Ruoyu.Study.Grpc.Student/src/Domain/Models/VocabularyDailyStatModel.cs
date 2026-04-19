using System;

namespace Ruoyu.Study.Student.Domain.Models;

public class VocabularyDailyStatModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string StudentId { get; set; } = string.Empty;
    public string BookId { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public int ReviewCount { get; set; }
    public int CorrectCount { get; set; }
}
