using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;

namespace QuantumZhou.Identity.Validators;

public class RefreshTokenValidator : IIdentityValidator
{
    private readonly IdentityDbContext _dbContext;
    private readonly ILogger<RefreshTokenValidator> _logger;

    public RefreshTokenValidator(IdentityDbContext dbContext, ILogger<RefreshTokenValidator> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public string GrantType => "refresh_token";

    public async Task<ValidationResult> ValidateAsync(ValidationRequest request)
    {
        if (string.IsNullOrEmpty(request.RefreshToken))
        {
            _logger.LogWarning("刷新令牌验证失败: 令牌为空");
            return ValidationResult.Failure("刷新令牌不能为空");
        }

        var refreshToken = await _dbContext.RefreshTokens
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Token == request.RefreshToken);

        if (refreshToken == null)
        {
            _logger.LogWarning("刷新令牌验证失败: 令牌无效");
            return ValidationResult.Failure("刷新令牌无效");
        }

        if (refreshToken.IsRevoked)
        {
            _logger.LogWarning("刷新令牌验证失败: 令牌已撤销, UserId={UserId}", refreshToken.UserId);
            return ValidationResult.Failure("刷新令牌已撤销");
        }

        if (refreshToken.ExpiresAt < DateTime.UtcNow)
        {
            _logger.LogWarning("刷新令牌验证失败: 令牌已过期, UserId={UserId}", refreshToken.UserId);
            return ValidationResult.Failure("刷新令牌已过期");
        }

        if (!refreshToken.User.IsActive)
        {
            _logger.LogWarning("刷新令牌验证失败: 用户已禁用, UserId={UserId}", refreshToken.UserId);
            return ValidationResult.Failure("用户已被禁用");
        }

        _logger.LogInformation("刷新令牌验证成功: UserId={UserId}", refreshToken.UserId);
        return ValidationResult.Success(refreshToken.User, "RefreshToken");
    }
}
