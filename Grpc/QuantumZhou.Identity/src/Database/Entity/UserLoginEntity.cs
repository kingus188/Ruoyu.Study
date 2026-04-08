namespace Ruoyu.Study.Auth.Database.Entity;

public class UserLoginEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string LoginProvider { get; set; } = string.Empty;  // WeChat, Google, etc.
    public string ProviderKey { get; set; } = string.Empty;   // OpenId from external provider

    public UserEntity User { get; set; } = null!;
}
