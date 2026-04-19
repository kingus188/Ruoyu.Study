using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ruoyu.Study.Student.Database.Entities;

[Table("vocabulary_daily_stat")]
public class VocabularyDailyStatEntity
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Column("student_id")]
    [Required]
    [MaxLength(36)]
    public string StudentId { get; set; } = string.Empty;

    [Column("book_id")]
    [Required]
    [MaxLength(36)]
    public string BookId { get; set; } = string.Empty;

    [Column("date")]
    [Required]
    [MaxLength(10)]
    public string Date { get; set; } = string.Empty;

    [Column("review_count")]
    public int ReviewCount { get; set; }

    [Column("correct_count")]
    public int CorrectCount { get; set; }
}
