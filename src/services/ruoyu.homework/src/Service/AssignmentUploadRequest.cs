namespace Ruoyu.Study.Homework.Service;

public sealed class AssignmentUploadRequest
{
    public Guid HomeworkId { get; set; }
    public string StudentId { get; set; } = string.Empty;
    public Guid ActorId { get; set; }
    public List<string>? ImagePaths { get; set; }
}
