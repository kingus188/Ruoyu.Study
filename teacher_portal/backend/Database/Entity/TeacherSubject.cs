namespace TeacherWebApi.Database.Entity;

public class TeacherSubject
{
    public long Id { get; set; }
    public long TeacherId { get; set; }
    public int Subject { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public TeacherAccount Teacher { get; set; } = null!;
}
