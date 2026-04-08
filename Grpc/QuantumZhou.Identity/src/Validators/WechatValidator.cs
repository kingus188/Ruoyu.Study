using Microsoft.EntityFrameworkCore;
using QuantumZhou.Identity.Database;

namespace QuantumZhou.Identity.Validators;

public class WechatValidator : IIdentityValidator
{
    private readonly IdentityDbContext _dbContext;

    public WechatValidator(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public string GrantType => "wechat_code";

    public async Task<ValidationResult> ValidateAsync(ValidationRequest request)
    {
        if (string.IsNullOrEmpty(request.WechatCode))
        {
            return ValidationResult.Failure("微信授权码不能为空");
        }

        var openId = await GetWechatOpenIdAsync(request.WechatCode);
        if (string.IsNullOrEmpty(openId))
        {
            return ValidationResult.Failure("微信授权失败");
        }

        var userLogin = await _dbContext.UserLogins
            .Include(l => l.User)
            .FirstOrDefaultAsync(l => l.LoginProvider == "WeChat" && l.ProviderKey == openId);

        if (userLogin == null || !userLogin.User.IsActive)
        {
            return ValidationResult.Failure("该微信未绑定有效账户");
        }

        return ValidationResult.Success(userLogin.User, "WeChat");
    }

    private Task<string?> GetWechatOpenIdAsync(string code)
    {
        // TODO: 调用微信接口 https://api.weixin.qq.com/sns/jscode2session
        return Task.FromResult<string?>($"wechat_openid_{code}");
    }
}
