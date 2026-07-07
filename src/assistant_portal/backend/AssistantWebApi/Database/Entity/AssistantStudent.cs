using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AssistantWebApi.Database.Entity;

[Table("assistant_students")]
public class AssistantStudent
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }

    [Column("assistant_id")]
    public long AssistantId { get; set; }

    [Column("student_id")]
    public string StudentId { get; set; } = string.Empty;

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    [ForeignKey(nameof(AssistantId))]
    public AssistantAccount Assistant { get; set; } = null!;
}
