namespace AssistantWebApi.Models;

public class PasswordLoginRequest
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
