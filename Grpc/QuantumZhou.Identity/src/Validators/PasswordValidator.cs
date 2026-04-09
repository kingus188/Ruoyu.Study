using Microsoft.EntityFrameworkCore;
using QuantumZhou.Identity.Database;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;

namespace QuantumZhou.Identity.Validators;

public class PasswordValidator : IIdentityValidator
{
    private readonly IdentityDbContext _dbContext;
    private readonly ILogger<PasswordValidator> _logger;

    public PasswordValidator(IdentityDbContext dbContext, ILogger<PasswordValidator> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public string GrantType => "password";

    public async Task<ValidationResult> ValidateAsync(ValidationRequest request)
    {
        if (string.IsNullOrEmpty(request.Username) || string.IsNullOrEmpty(request.Password))
        {
            _logger.LogWarning("密码验证失败: 用户名或密码为空");
            return ValidationResult.Failure("用户名或密码不能为空");
        }

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Username == request.Username && u.IsActive);

        if (user == null)
        {
            _logger.LogWarning("密码验证失败: 用户不存在或已禁用, Username={Username}", request.Username);
            return ValidationResult.Failure("用户不存在");
        }

        if (!VerifyPasswordHash(request.Password, user.PasswordHash))
        {
            _logger.LogWarning("密码验证失败: 密码错误, Username={Username}", request.Username);
            return ValidationResult.Failure("用户名或密码错误");
        }

        _logger.LogInformation("密码验证成功: Username={Username}", request.Username);
        return ValidationResult.Success(user, "Password");
    }

    private static bool VerifyPasswordHash(string password, string storedHash)
    {
        return BCrypt.Net.BCrypt.Verify(password, storedHash);
    }
}

/// <summary>
/// 密码哈希工具类
/// </summary>
public static class PasswordHasher
{
    private const int WorkFactor = 11;

    /// <summary>
    /// 对密码进行哈希处理
    /// </summary>
    public static string HashPassword(string password)
    {
        return BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);
    }
}
