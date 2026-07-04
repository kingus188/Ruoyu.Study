namespace AssistantWebApi.Database.Entity;

public class AssistantAccount
{
    public long Id { get; set; }
    public string? UserId { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string? Username { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<AssistantSubject> Subjects { get; set; } = [];
}
