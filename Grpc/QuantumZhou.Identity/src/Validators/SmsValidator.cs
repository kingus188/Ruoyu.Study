using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;

namespace QuantumZhou.Identity.Validators;

public class SmsValidator : IIdentityValidator
{
    private readonly IdentityDbContext _dbContext;
    private readonly ILogger<SmsValidator> _logger;

    public SmsValidator(IdentityDbContext dbContext, ILogger<SmsValidator> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public string GrantType => "sms";

    public async Task<ValidationResult> ValidateAsync(ValidationRequest request)
    {
        if (string.IsNullOrEmpty(request.Phone) || string.IsNullOrEmpty(request.Code))
        {
            _logger.LogWarning("短信验证失败: 手机号或验证码为空");
            return ValidationResult.Failure("手机号或验证码不能为空");
        }

        // TODO: 从Redis缓存中验证短信验证码
        if (request.Code != "123456")
        {
            _logger.LogWarning("短信验证失败: 验证码错误或已过期, Phone={Phone}", request.Phone);
            return ValidationResult.Failure("验证码错误或已过期");
        }

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Phone == request.Phone && u.IsActive);

        if (user == null)
        {
            _logger.LogWarning("短信验证失败: 该手机号未注册, Phone={Phone}", request.Phone);
            return ValidationResult.Failure("该手机号未注册");
        }

        _logger.LogInformation("短信验证成功: Phone={Phone}", request.Phone);
        return ValidationResult.Success(user, "Sms");
    }
}
