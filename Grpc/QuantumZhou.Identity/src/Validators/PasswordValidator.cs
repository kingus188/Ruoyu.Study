using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Auth.Database;

namespace Ruoyu.Study.Auth.Validators;

/// <summary>
/// 账密验证器
/// </summary>
public class PasswordValidator : IIdentityValidator
{
    private readonly IdentityDbContext _dbContext;

    public PasswordValidator(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public string GrantType => "password";

    public async Task<ValidationResult> ValidateAsync(ValidationRequest request)
    {
        if (string.IsNullOrEmpty(request.Username) || string.IsNullOrEmpty(request.Password))
        {
            return ValidationResult.Failure("用户名或密码不能为空");
        }

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Username == request.Username && u.IsActive);

        if (user == null)
        {
            return ValidationResult.Failure("用户不存在");
        }

        // 验证密码Hash
        if (!VerifyPasswordHash(request.Password, user.PasswordHash))
        {
            return ValidationResult.Failure("用户名或密码错误");
        }

        return ValidationResult.Success(user, "Password");
    }

    private static bool VerifyPasswordHash(string password, string storedHash)
    {
        // 简单的 SHA256 哈希验证，实际生产环境应使用 BCrypt 或 Argon2
        using var sha256 = SHA256.Create();
        var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
        var hashedPassword = Convert.ToBase64String(hashedBytes);
        return hashedPassword == storedHash;
    }
}
