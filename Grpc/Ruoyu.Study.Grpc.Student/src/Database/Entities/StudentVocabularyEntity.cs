using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ruoyu.Study.Student.Database.Entities;

[Table("student_vocabulary")]
public class StudentVocabularyEntity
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

    [Column("word_id")]
    [Required]
    [MaxLength(36)]
    public string WordId { get; set; } = string.Empty;

    [Column("added_at")]
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

    [Column("next_review")]
    public DateTime NextReview { get; set; }

    [Column("review_count")]
    public int ReviewCount { get; set; }

    [Column("correct_count")]
    public int CorrectCount { get; set; }

    [Column("last_review")]
    public DateTime? LastReview { get; set; }

    [Column("mastery_level")]
    public int MasteryLevel { get; set; }
}
