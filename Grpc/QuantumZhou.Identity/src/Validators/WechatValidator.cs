using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Auth.Database;

namespace Ruoyu.Study.Auth.Validators;

/// <summary>
/// 微信登录验证器
/// </summary>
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

        // TODO: 调用微信接口，用code换取OpenId
        // 这里简化处理，模拟获取到OpenId
        var openId = await GetWechatOpenIdAsync(request.WechatCode);
        if (string.IsNullOrEmpty(openId))
        {
            return ValidationResult.Failure("微信授权失败");
        }

        // 查找该OpenId绑定的本地用户
        var userLogin = await _dbContext.UserLogins
            .Include(l => l.User)
            .FirstOrDefaultAsync(l => l.LoginProvider == "WeChat" && l.ProviderKey == openId);

        if (userLogin == null || !userLogin.User.IsActive)
        {
            return ValidationResult.Failure("该微信未绑定有效账户");
        }

        return ValidationResult.Success(userLogin.User, "WeChat");
    }

    /// <summary>
    /// 调用微信接口换取OpenId (模拟)
    /// </summary>
    private Task<string?> GetWechatOpenIdAsync(string code)
    {
        // TODO: 实际实现应调用微信接口
        // https://api.weixin.qq.com/sns/jscode2session?appid=APPID&secret=SECRET&js_code=CODE&grant_type=authorization_code
        // 模拟返回
        return Task.FromResult<string?>( $"wechat_openid_{code}");
    }
}
