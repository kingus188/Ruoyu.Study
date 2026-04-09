using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;

namespace QuantumZhou.Identity.Validators;

public class WechatValidator : IIdentityValidator
{
    private readonly IdentityDbContext _dbContext;
    private readonly ILogger<WechatValidator> _logger;

    public WechatValidator(IdentityDbContext dbContext, ILogger<WechatValidator> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public string GrantType => "wechat_code";

    public async Task<ValidationResult> ValidateAsync(ValidationRequest request)
    {
        if (string.IsNullOrEmpty(request.WechatCode))
        {
            _logger.LogWarning("微信验证失败: 授权码为空");
            return ValidationResult.Failure("微信授权码不能为空");
        }

        var openId = await GetWechatOpenIdAsync(request.WechatCode);
        if (string.IsNullOrEmpty(openId))
        {
            _logger.LogWarning("微信验证失败: 获取OpenId失败");
            return ValidationResult.Failure("微信授权失败");
        }

        var userLogin = await _dbContext.UserLogins
            .Include(l => l.User)
            .FirstOrDefaultAsync(l => l.LoginProvider == "WeChat" && l.ProviderKey == openId);

        if (userLogin == null || !userLogin.User.IsActive)
        {
            _logger.LogWarning("微信验证失败: 该微信未绑定有效账户, OpenId={OpenId}", openId);
            return ValidationResult.Failure("该微信未绑定有效账户");
        }

        _logger.LogInformation("微信验证成功: OpenId={OpenId}, UserId={UserId}", openId, userLogin.User.Id);
        return ValidationResult.Success(userLogin.User, "WeChat");
    }

    private Task<string?> GetWechatOpenIdAsync(string code)
    {
        // TODO: 调用微信接口 https://api.weixin.qq.com/sns/jscode2session
        return Task.FromResult<string?>($"wechat_openid_{code}");
    }
}
