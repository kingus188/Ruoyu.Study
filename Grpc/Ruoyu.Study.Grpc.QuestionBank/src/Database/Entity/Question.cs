using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ruoyu.Study.QuestionBank.Database.Entity;

[Table("question")]
public class Question
{
    [Key]
    [Column("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [Column("level")]
    public int Level { get; set; }

    [Column("type")]
    public int Type { get; set; }

    [Column("width")]
    public int Width { get; set; }

    [Column("height")]
    public int Height { get; set; }

    [Column("picture_paths")]
    public string? PicturePaths { get; set; }

    [Column("content")]
    public string? Content { get; set; }

    [Column("user_id")]
    public string? UserId { get; set; }

    [Column("student_id")]
    public string? StudentId { get; set; }

    [Column("mistake_id")]
    public string? MistakeId { get; set; }

    [Column("subject")]
    public int Subject { get; set; }

    [Column("grade")]
    public int Grade { get; set; }

    public virtual ICollection<QuestionKnowledge> QuestionKnowledges { get; set; } = new List<QuestionKnowledge>();

    [NotMapped]
    public List<string> PicturePathList
    {
        get => string.IsNullOrEmpty(PicturePaths)
            ? new List<string>()
            : System.Text.Json.JsonSerializer.Deserialize<List<string>>(PicturePaths) ?? new List<string>();
        set => PicturePaths = System.Text.Json.JsonSerializer.Serialize(value);
    }
}
