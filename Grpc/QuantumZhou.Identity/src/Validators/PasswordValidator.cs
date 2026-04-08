using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using QuantumZhou.Identity.Database;

namespace QuantumZhou.Identity.Validators;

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

        if (!VerifyPasswordHash(request.Password, user.PasswordHash))
        {
            return ValidationResult.Failure("用户名或密码错误");
        }

        return ValidationResult.Success(user, "Password");
    }

    private static bool VerifyPasswordHash(string password, string storedHash)
    {
        using var sha256 = SHA256.Create();
        var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
        var hashedPassword = Convert.ToBase64String(hashedBytes);
        return hashedPassword == storedHash;
    }
}
