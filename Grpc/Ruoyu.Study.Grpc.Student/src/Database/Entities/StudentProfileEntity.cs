using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ruoyu.Study.Student.Database.Entities;

[Table("student_profile")]
public class StudentProfileEntity
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Column("name")]
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Column("grade")]
    public int Grade { get; set; }

    [Column("current_score")]
    public int CurrentScore { get; set; }

    [Column("level")]
    public int Level { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    [ConcurrencyCheck]
    public DateTime UpdatedAt { get; set; }
}
