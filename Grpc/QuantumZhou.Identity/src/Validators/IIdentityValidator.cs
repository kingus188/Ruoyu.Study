using Ruoyu.Study.Auth.Database.Entity;

namespace Ruoyu.Study.Auth.Validators;

/// <summary>
/// 身份验证器接口 - 策略模式
/// </summary>
public interface IIdentityValidator
{
    /// <summary>
    /// 验证方式标识
    /// </summary>
    string GrantType { get; }

    /// <summary>
    /// 验证凭证并返回本地用户
    /// </summary>
    /// <param name="request">验证请求参数</param>
    /// <returns>验证结果</returns>
    Task<ValidationResult> ValidateAsync(ValidationRequest request);
}

/// <summary>
/// 验证请求
/// </summary>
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

/// <summary>
/// 验证结果
/// </summary>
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
