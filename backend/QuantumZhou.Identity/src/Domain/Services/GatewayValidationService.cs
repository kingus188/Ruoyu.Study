using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Domain.Validators;
using System.Security.Cryptography;

namespace QuantumZhou.Identity.Domain.Services;

public class GatewayValidationService
{
    private readonly IdentityDbContext _dbContext;
    private readonly AdminAppOptions _adminAppOptions;
    private readonly ILogger<GatewayValidationService> _logger;

    public GatewayValidationService(
        IdentityDbContext dbContext,
        AdminAppOptions adminAppOptions,
        ILogger<GatewayValidationService> logger)
    {
        _dbContext = dbContext;
        _adminAppOptions = adminAppOptions;
        _logger = logger;
    }

    public async Task<ValidationResult> ValidateAsync(string appId, string? appSecret)
    {
        if (string.IsNullOrEmpty(appSecret))
        {
            return ValidationResult.Failure("AppSecret is required");
        }

        if (appId == _adminAppOptions.AppId)
        {
            var secretBytes = System.Text.Encoding.UTF8.GetBytes(appSecret);
            var expectedBytes = System.Text.Encoding.UTF8.GetBytes(_adminAppOptions.AppSecret);
            if (secretBytes.Length == expectedBytes.Length && 
                CryptographicOperations.FixedTimeEquals(secretBytes, expectedBytes))
            {
                _logger.LogDebug("Admin app validated from configuration: AppId={AppId}", appId);
                return ValidationResult.Success(new AccountEntity { Id = Guid.Empty }, "Gateway");
            }
        }

        var app = await _dbContext.AppRegistrations.FirstOrDefaultAsync(a => a.AppId == appId);
        if (app == null)
        {
            return ValidationResult.Failure("AppId not registered");
        }

        if (!app.IsActive)
        {
            return ValidationResult.Failure("App is disabled");
        }

        if (app.CallbackExpiresAt.HasValue && app.CallbackExpiresAt < DateTime.UtcNow)
        {
            return ValidationResult.Failure("App registration has expired");
        }

        if (!BCrypt.Net.BCrypt.Verify(appSecret, app.AppSecretHash))
        {
            return ValidationResult.Failure("AppSecret mismatch");
        }

        return ValidationResult.Success(new AccountEntity { Id = Guid.Empty }, "Gateway");
    }
}
