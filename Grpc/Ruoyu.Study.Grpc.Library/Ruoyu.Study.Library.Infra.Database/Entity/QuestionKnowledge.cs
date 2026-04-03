using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ruoyu.Study.Library.Infra.Database.Entity;

[Table("question_knowledge")]
public class QuestionKnowledge
{
    [Key]
    [Column("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [Column("question_id")]
    [Required]
    public string QuestionId { get; set; } = string.Empty;

    [Column("knowledge_id")]
    [Required]
    public string KnowledgeId { get; set; } = string.Empty;

    [Column("weight")]
    public double Weight { get; set; } = 1.0;

    [ForeignKey("QuestionId")]
    public virtual Question Question { get; set; } = null!;

    [ForeignKey("KnowledgeId")]
    public virtual Knowledge Knowledge { get; set; } = null!;
}
