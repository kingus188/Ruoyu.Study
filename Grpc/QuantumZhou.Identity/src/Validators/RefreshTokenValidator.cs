using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Auth.Database;

namespace Ruoyu.Study.Auth.Validators;

/// <summary>
/// 刷新令牌验证器
/// </summary>
public class RefreshTokenValidator : IIdentityValidator
{
    private readonly IdentityDbContext _dbContext;

    public RefreshTokenValidator(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public string GrantType => "refresh_token";

    public async Task<ValidationResult> ValidateAsync(ValidationRequest request)
    {
        if (string.IsNullOrEmpty(request.RefreshToken))
        {
            return ValidationResult.Failure("刷新令牌不能为空");
        }

        var refreshToken = await _dbContext.RefreshTokens
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Token == request.RefreshToken);

        if (refreshToken == null)
        {
            return ValidationResult.Failure("刷新令牌无效");
        }

        if (refreshToken.IsRevoked)
        {
            return ValidationResult.Failure("刷新令牌已撤销");
        }

        if (refreshToken.ExpiresAt < DateTime.UtcNow)
        {
            return ValidationResult.Failure("刷新令牌已过期");
        }

        if (!refreshToken.User.IsActive)
        {
            return ValidationResult.Failure("用户已被禁用");
        }

        return ValidationResult.Success(refreshToken.User, "RefreshToken");
    }
}
