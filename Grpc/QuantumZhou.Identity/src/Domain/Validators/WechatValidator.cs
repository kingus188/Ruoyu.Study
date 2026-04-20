using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;

namespace QuantumZhou.Identity.Domain.Validators;

public class WechatValidator : IIdentityValidator
{
    private readonly IdentityDbContext _dbContext;
    private readonly ILogger<WechatValidator> _logger;

    public WechatValidator(IdentityDbContext dbContext, ILogger<WechatValidator> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public string GrantType => IdentityConstants.GrantTypeWechat;

    public async Task<ValidationResult> ValidateAsync(ValidationRequest request)
    {
        if (string.IsNullOrEmpty(request.WechatCode))
        {
            _logger.LogWarning("WeChat validation failed: code is empty");
            return ValidationResult.Failure("WeChat code cannot be empty");
        }

        var openId = await GetWechatOpenIdAsync(request.WechatCode);
        if (string.IsNullOrEmpty(openId))
        {
            _logger.LogWarning("WeChat validation failed: failed to get OpenId");
            return ValidationResult.Failure("WeChat authentication failed");
        }

        var userLogin = await _dbContext.UserLogins
            .FirstOrDefaultAsync(l => l.ProviderName == IdentityConstants.AuthMethodWechat && l.ProviderUserId == openId);

        if (userLogin == null)
        {
            _logger.LogWarning("WeChat validation failed: WeChat not bound to any account, OpenId={OpenId}", openId);
            return ValidationResult.Failure("WeChat is not bound to any account");
        }

        var account = await _dbContext.Accounts.FirstOrDefaultAsync(a => a.Id == userLogin.AccountId);
        if (account == null || !account.IsActive)
        {
            _logger.LogWarning("WeChat validation failed: account not found or disabled, OpenId={OpenId}", openId);
            return ValidationResult.Failure("Account is disabled");
        }

        _logger.LogInformation("WeChat validated successfully: OpenId={OpenId}, AccountId={AccountId}", openId, account.Id);
        return ValidationResult.Success(account, IdentityConstants.AuthMethodWechat);
    }

    private Task<string?> GetWechatOpenIdAsync(string code)
    {
        // TODO: Call WeChat API https://api.weixin.qq.com/sns/jscode2session
        return Task.FromResult<string?>($"wechat_openid_{code}");
    }
}