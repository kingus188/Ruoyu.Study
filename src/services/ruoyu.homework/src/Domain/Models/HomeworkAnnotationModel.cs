namespace Ruoyu.Study.Homework.Domain.Models;

public class HomeworkAnnotationModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid HomeworkId { get; set; }
    public string SourceImagePath { get; set; } = string.Empty;
    public Guid? CurrentRevisionId { get; set; }
    public int CurrentRevisionNumber { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<HomeworkAnnotationRevisionModel> Revisions { get; set; } = new();
}

public class HomeworkAnnotationRevisionModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnnotationId { get; set; }
    public int RevisionNumber { get; set; }
    public Guid? BaseRevisionId { get; set; }
    public string DocumentJson { get; set; } = "{\"version\":1,\"marks\":[]}";
    public string RenderedImagePath { get; set; } = string.Empty;
    public Guid TeacherId { get; set; }
    public string ChangeKind { get; set; } = "save";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
