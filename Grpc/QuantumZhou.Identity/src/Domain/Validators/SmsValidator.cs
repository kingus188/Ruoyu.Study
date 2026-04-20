using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;

namespace QuantumZhou.Identity.Domain.Validators;

public class SmsValidator : IIdentityValidator
{
    private readonly IdentityDbContext _dbContext;
    private readonly ILogger<SmsValidator> _logger;

    public SmsValidator(IdentityDbContext dbContext, ILogger<SmsValidator> logger)
    {
        _dbContext = dbContext;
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

        // TODO: Verify SMS code from Redis cache
        if (request.Code != "123456")
        {
            _logger.LogWarning("SMS validation failed: wrong or expired code, Phone={Phone}", request.Phone);
            return ValidationResult.Failure("Wrong or expired verification code");
        }

        var userLogin = await _dbContext.UserLogins
            .FirstOrDefaultAsync(l => l.ProviderName == IdentityConstants.AuthMethodSms && l.ProviderUserId == request.Phone);

        if (userLogin == null)
        {
            _logger.LogWarning("SMS validation failed: phone not registered, Phone={Phone}", request.Phone);
            return ValidationResult.Failure("Phone number not registered");
        }

        var account = await _dbContext.Accounts.FirstOrDefaultAsync(a => a.Id == userLogin.AccountId);
        if (account == null || !account.IsActive)
        {
            _logger.LogWarning("SMS validation failed: account disabled, Phone={Phone}", request.Phone);
            return ValidationResult.Failure("Account is disabled");
        }

        _logger.LogInformation("SMS validated successfully: Phone={Phone}", request.Phone);
        return ValidationResult.Success(account, IdentityConstants.AuthMethodSms);
    }
}