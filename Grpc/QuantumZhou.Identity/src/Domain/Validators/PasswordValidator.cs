using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Repositories;
using QuantumZhou.Identity.Domain.Services;

namespace QuantumZhou.Identity.Domain.Validators;

public class PasswordValidator : IIdentityValidator
{
    private readonly IPasswordCredentialRepository _passwordCredentialRepository;
    private readonly IAccountRepository _accountRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ILogger<PasswordValidator> _logger;

    public PasswordValidator(
        IPasswordCredentialRepository passwordCredentialRepository,
        IAccountRepository accountRepository,
        IPasswordHasher passwordHasher,
        ILogger<PasswordValidator> logger)
    {
        _passwordCredentialRepository = passwordCredentialRepository;
        _accountRepository = accountRepository;
        _passwordHasher = passwordHasher;
        _logger = logger;
    }

    public string GrantType => IdentityConstants.GrantTypePassword;

    public async Task<ValidationResult> ValidateAsync(ValidationRequest request)
    {
        if (string.IsNullOrEmpty(request.Username) || string.IsNullOrEmpty(request.Password))
        {
            _logger.LogWarning("Password validation failed: username or password is empty");
            return ValidationResult.Failure("Username or password cannot be empty");
        }

        var credential = await _passwordCredentialRepository.GetByUsernameAsync(request.Username);

        if (credential == null)
        {
            _logger.LogWarning("Password validation failed: username not found, Username={Username}", request.Username);
            return ValidationResult.Failure("Wrong username or password");
        }

        var account = await _accountRepository.GetByIdAsync(credential.AccountId);
        if (account == null || !account.IsActive)
        {
            _logger.LogWarning("Password validation failed: account not found or disabled, Username={Username}", request.Username);
            return ValidationResult.Failure("Account is disabled");
        }

        if (!_passwordHasher.VerifyPassword(request.Password, credential.PasswordHash))
        {
            _logger.LogWarning("Password validation failed: wrong password, Username={Username}", request.Username);
            return ValidationResult.Failure("Wrong username or password");
        }

        _logger.LogInformation("Password validated successfully: Username={Username}", request.Username);
        return ValidationResult.Success(account, IdentityConstants.AuthMethodPassword, credential.Username);
    }
}
