using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ruoyu.Study.Student.Database.Entities;

[Table("check_in_item")]
public class CheckInItemEntity
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Column("check_in_id")]
    [Required]
    [MaxLength(36)]
    public Guid CheckInId { get; set; }

    [Column("type")]
    public int Type { get; set; }

    [Column("word_id")]
    [MaxLength(36)]
    public string? WordId { get; set; }

    [Column("is_completed")]
    public bool IsCompleted { get; set; }

    [Column("completed_at")]
    public DateTime? CompletedAt { get; set; }

    [ForeignKey("CheckInId")]
    public virtual CheckInEntity CheckIn { get; set; } = null!;
}
