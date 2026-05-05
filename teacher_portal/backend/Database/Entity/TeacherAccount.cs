namespace TeacherWebApi.Database.Entity;

public class TeacherAccount
{
    public long Id { get; set; }
    public string? UserId { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string? Username { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
