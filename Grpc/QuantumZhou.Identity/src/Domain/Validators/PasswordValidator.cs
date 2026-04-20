using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;

namespace QuantumZhou.Identity.Domain.Validators;

public class PasswordValidator : IIdentityValidator
{
    private readonly IdentityDbContext _dbContext;
    private readonly ILogger<PasswordValidator> _logger;

    public PasswordValidator(IdentityDbContext dbContext, ILogger<PasswordValidator> logger)
    {
        _dbContext = dbContext;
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

        var credential = await _dbContext.PasswordCredentials
            .FirstOrDefaultAsync(c => c.Username == request.Username);

        if (credential == null)
        {
            _logger.LogWarning("Password validation failed: username not found, Username={Username}", request.Username);
            return ValidationResult.Failure("Wrong username or password");
        }

        var account = await _dbContext.Accounts.FirstOrDefaultAsync(a => a.Id == credential.AccountId);
        if (account == null || !account.IsActive)
        {
            _logger.LogWarning("Password validation failed: account not found or disabled, Username={Username}", request.Username);
            return ValidationResult.Failure("Account is disabled");
        }

        if (!VerifyPasswordHash(request.Password, credential.PasswordHash))
        {
            _logger.LogWarning("Password validation failed: wrong password, Username={Username}", request.Username);
            return ValidationResult.Failure("Wrong username or password");
        }

        _logger.LogInformation("Password validated successfully: Username={Username}", request.Username);
        return ValidationResult.Success(account, IdentityConstants.AuthMethodPassword, credential.Username);
    }

    private static bool VerifyPasswordHash(string password, string storedHash)
    {
        return BCrypt.Net.BCrypt.Verify(password, storedHash);
    }
}

public static class PasswordHasher
{
    private const int WorkFactor = IdentityConstants.BCryptWorkFactor;

    public static string HashPassword(string password)
    {
        return BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);
    }
}