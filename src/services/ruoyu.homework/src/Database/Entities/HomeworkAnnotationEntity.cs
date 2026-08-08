using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ruoyu.Study.Homework.Database.Entities;

[Table("homework_annotation")]
public class HomeworkAnnotationEntity
{
    [Key, Column("id")]
    public Guid Id { get; set; }
    [Column("homework_id")]
    public Guid HomeworkId { get; set; }
    [Column("source_image_path")]
    public string SourceImagePath { get; set; } = string.Empty;
    [Column("current_revision_id")]
    public Guid? CurrentRevisionId { get; set; }
    [Column("current_revision_number")]
    public int CurrentRevisionNumber { get; set; }
    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; }
    [Column("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; }
    public HomeworkEntity Homework { get; set; } = null!;
    public List<HomeworkAnnotationRevisionEntity> Revisions { get; set; } = new();
}

[Table("homework_annotation_revision")]
public class HomeworkAnnotationRevisionEntity
{
    [Key, Column("id")]
    public Guid Id { get; set; }
    [Column("annotation_id")]
    public Guid AnnotationId { get; set; }
    [Column("revision_number")]
    public int RevisionNumber { get; set; }
    [Column("base_revision_id")]
    public Guid? BaseRevisionId { get; set; }
    [Column("document_json", TypeName = "jsonb")]
    public string DocumentJson { get; set; } = "{}";
    [Column("rendered_image_path")]
    public string RenderedImagePath { get; set; } = string.Empty;
    [Column("teacher_id")]
    public Guid TeacherId { get; set; }
    [Column("change_kind")]
    public string ChangeKind { get; set; } = "save";
    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; }
    public HomeworkAnnotationEntity Annotation { get; set; } = null!;
}
