using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Auth.Database;

namespace Ruoyu.Study.Auth.Validators;

/// <summary>
/// 短信验证码验证器
/// </summary>
public class SmsValidator : IIdentityValidator
{
    private readonly IdentityDbContext _dbContext;

    public SmsValidator(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public string GrantType => "sms";

    public async Task<ValidationResult> ValidateAsync(ValidationRequest request)
    {
        if (string.IsNullOrEmpty(request.Phone) || string.IsNullOrEmpty(request.Code))
        {
            return ValidationResult.Failure("手机号或验证码不能为空");
        }

        // TODO: 从Redis缓存中验证短信验证码
        // 这里简化处理，实际应该验证Redis中的验证码是否正确且未过期
        // 模拟验证：验证码 "123456" 固定有效
        if (request.Code != "123456")
        {
            return ValidationResult.Failure("验证码错误或已过期");
        }

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Phone == request.Phone && u.IsActive);

        if (user == null)
        {
            return ValidationResult.Failure("该手机号未注册");
        }

        return ValidationResult.Success(user, "Sms");
    }
}
