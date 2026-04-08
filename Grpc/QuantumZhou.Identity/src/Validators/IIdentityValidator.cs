using QuantumZhou.Identity.Database.Entity;

namespace QuantumZhou.Identity.Validators;

public interface IIdentityValidator
{
    string GrantType { get; }
    Task<ValidationResult> ValidateAsync(ValidationRequest request);
}

public class ValidationRequest
{
    public string GrantType { get; set; } = string.Empty;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? Phone { get; set; }
    public string? Code { get; set; }
    public string? WechatCode { get; set; }
    public string? RefreshToken { get; set; }
    public string? Scope { get; set; }
    public string? AppId { get; set; }
    public string? AppSecret { get; set; }
    public string? ClientType { get; set; }
}

public class ValidationResult
{
    public bool IsSuccess { get; set; }
    public string? ErrorMessage { get; set; }
    public UserEntity? User { get; set; }
    public string? AuthMethod { get; set; }

    public static ValidationResult Success(UserEntity user, string authMethod) => new()
    {
        IsSuccess = true,
        User = user,
        AuthMethod = authMethod
    };

    public static ValidationResult Failure(string message) => new()
    {
        IsSuccess = false,
        ErrorMessage = message
    };
}
