namespace QuantumZhou.Identity.Database.Entity;

public class UserClaimEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string ClaimType { get; set; } = string.Empty;
    public string ClaimValue { get; set; } = string.Empty;

    public UserEntity User { get; set; } = null!;
}
