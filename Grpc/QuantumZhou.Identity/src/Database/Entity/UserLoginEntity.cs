namespace QuantumZhou.Identity.Database.Entity;

public class UserLoginEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string LoginProvider { get; set; } = string.Empty;
    public string ProviderKey { get; set; } = string.Empty;

    public UserEntity User { get; set; } = null!;
}
