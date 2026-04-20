using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Repositories;
using QuantumZhou.Identity.Domain.Services.Sms;

namespace QuantumZhou.Identity.Domain.Validators;

public class SmsValidator : IIdentityValidator
{
    private readonly IAccountRepository _accountRepository;
    private readonly IOtpService _otpService;
    private readonly ILogger<SmsValidator> _logger;

    public SmsValidator(
        IAccountRepository accountRepository,
        IOtpService otpService,
        ILogger<SmsValidator> logger)
    {
        _accountRepository = accountRepository;
        _otpService = otpService;
        _logger = logger;
    }

    public string GrantType => IdentityConstants.GrantTypeSms;

    public async Task<ValidationResult> ValidateAsync(ValidationRequest request)
    {
        if (string.IsNullOrEmpty(request.Phone) || string.IsNullOrEmpty(request.Code))
        {
            _logger.LogWarning("SMS validation failed: phone or code is empty");
            return ValidationResult.Failure("Phone or code cannot be empty");
        }

        var verified = await _otpService.VerifyAsync(request.Phone, request.Code);
        if (!verified)
        {
            _logger.LogWarning("SMS validation failed: wrong or expired code, Phone={Phone}", request.Phone);
            return ValidationResult.Failure("Wrong or expired verification code");
        }

        var account = await _accountRepository.GetByLoginProviderAsync(
            IdentityConstants.AuthMethodSms, request.Phone);

        if (account == null)
        {
            _logger.LogWarning("SMS validation failed: phone not registered, Phone={Phone}", request.Phone);
            return ValidationResult.Failure("Phone number not registered");
        }

        if (!account.IsActive)
        {
            _logger.LogWarning("SMS validation failed: account disabled, Phone={Phone}", request.Phone);
            return ValidationResult.Failure("Account is disabled");
        }

        _logger.LogInformation("SMS validated successfully: Phone={Phone}", request.Phone);
        return ValidationResult.Success(account, IdentityConstants.AuthMethodSms);
    }
}
