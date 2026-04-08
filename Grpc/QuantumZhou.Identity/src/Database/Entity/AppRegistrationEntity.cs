namespace QuantumZhou.Identity.Database.Entity;

public class AppRegistrationEntity
{
    public Guid Id { get; set; }
    public string AppId { get; set; } = string.Empty;
    public string AppSecret { get; set; } = string.Empty;
    public string AppName { get; set; } = string.Empty;
    public string? CallbackUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
}
