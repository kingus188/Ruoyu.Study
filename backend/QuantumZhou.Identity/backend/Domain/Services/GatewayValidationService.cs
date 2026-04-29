using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Domain.Validators;

namespace QuantumZhou.Identity.Domain.Services;

public class GatewayValidationService
{
    private readonly IdentityDbContext _dbContext;
    private readonly ILogger<GatewayValidationService> _logger;

    public GatewayValidationService(
        IdentityDbContext dbContext,
        ILogger<GatewayValidationService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<ValidationResult> ValidateAsync(string appId, string? appSecret)
    {
        if (string.IsNullOrEmpty(appSecret))
        {
            return ValidationResult.Failure("AppSecret is required");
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
