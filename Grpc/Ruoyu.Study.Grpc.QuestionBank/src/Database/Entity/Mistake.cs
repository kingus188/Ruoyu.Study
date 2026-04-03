using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ruoyu.Study.QuestionBank.Database.Entity;

[Table("mistake")]
public class Mistake
{
    [Key]
    [Column("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [Column("student_id")]
    [Required]
    public string StudentId { get; set; } = string.Empty;

    [Column("subject")]
    public int Subject { get; set; }

    [Column("grade")]
    public int Grade { get; set; }

    [Column("date")]
    public DateTime Date { get; set; }

    [Column("image_paths")]
    public string? ImagePaths { get; set; }

    [Column("thumb_paths")]
    public string? ThumbPaths { get; set; }

    [Column("content")]
    public string? Content { get; set; }

    [Column("correct_answer")]
    [MaxLength(500)]
    public string? CorrectAnswer { get; set; }

    [Column("student_answer")]
    [MaxLength(500)]
    public string? StudentAnswer { get; set; }

    [Column("type")]
    public int Type { get; set; }

    [Column("library_id")]
    public string? LibraryId { get; set; }

    [Column("comments")]
    public string? Comments { get; set; }

    [Column("is_archived")]
    public bool IsArchived { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime? UpdatedAt { get; set; }

    [NotMapped]
    public List<string> ImagePathList
    {
        get => string.IsNullOrEmpty(ImagePaths)
            ? new List<string>()
            : System.Text.Json.JsonSerializer.Deserialize<List<string>>(ImagePaths) ?? new List<string>();
        set => ImagePaths = System.Text.Json.JsonSerializer.Serialize(value);
    }

    [NotMapped]
    public List<string> ThumbPathList
    {
        get => string.IsNullOrEmpty(ThumbPaths)
            ? new List<string>()
            : System.Text.Json.JsonSerializer.Deserialize<List<string>>(ThumbPaths) ?? new List<string>();
        set => ThumbPaths = System.Text.Json.JsonSerializer.Serialize(value);
    }
}
