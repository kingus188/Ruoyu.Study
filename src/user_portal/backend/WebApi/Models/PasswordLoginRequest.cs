namespace WebApi.Models;

public sealed class PasswordLoginRequest
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
