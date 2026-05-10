using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ruoyu.Study.Homework.Database.Entities;

[Table("homework_detail")]
public class HomeworkDetailEntity
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Column("homework_id")]
    [Required]
    public Guid HomeworkId { get; set; }

    [Column("image_paths")]
    public List<string> ImagePaths { get; set; } = new();

    [Column("comments")]
    public string? Comments { get; set; }

    [ForeignKey("HomeworkId")]
    public virtual HomeworkEntity Homework { get; set; } = null!;
}
