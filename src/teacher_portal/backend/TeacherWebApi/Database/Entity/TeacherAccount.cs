namespace TeacherWebApi.Database.Entity;

public class TeacherAccount
{
    public long Id { get; set; }
    public string? UserId { get; set; }
    public bool StudentPortalEnabled { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string? Username { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<TeacherSubject> Subjects { get; set; } = [];
}
