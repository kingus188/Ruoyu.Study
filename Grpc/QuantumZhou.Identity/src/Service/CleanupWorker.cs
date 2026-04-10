using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;

namespace QuantumZhou.Identity.Service;

/// <summary>
/// Background service that periodically cleans up expired data:
/// - Revoked or expired refresh tokens
/// - Expired app callback registrations
/// - Expired RSA keys
/// </summary>
public class CleanupWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<CleanupWorker> _logger;
    private readonly TimeSpan _interval = TimeSpan.FromHours(24);

    public CleanupWorker(IServiceProvider serviceProvider, ILogger<CleanupWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Cleanup background service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CleanupExpiredDataAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Cleanup task failed");
            }

            await Task.Delay(_interval, stoppingToken);
        }
    }

    private async Task CleanupExpiredDataAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting cleanup of expired data...");

        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();

        var expiredRefreshTokens = await dbContext.RefreshTokens
            .Where(r => r.IsRevoked || r.ExpiresAt < DateTime.UtcNow)
            .ToListAsync(cancellationToken);

        if (expiredRefreshTokens.Count > 0)
        {
            dbContext.RefreshTokens.RemoveRange(expiredRefreshTokens);
            _logger.LogInformation("Deleted {Count} expired refresh tokens", expiredRefreshTokens.Count);
        }

        var expiredAppRegistrations = await dbContext.AppRegistrations
            .Where(a => a.CallbackExpiresAt.HasValue && a.CallbackExpiresAt < DateTime.UtcNow)
            .ToListAsync(cancellationToken);

        if (expiredAppRegistrations.Count > 0)
        {
            dbContext.AppRegistrations.RemoveRange(expiredAppRegistrations);
            _logger.LogInformation("Deleted {Count} expired app registrations", expiredAppRegistrations.Count);
        }

        var expiredKeys = await dbContext.SecurityKeys
            .Where(k => k.ExpiresAt < DateTime.UtcNow && !k.IsActive)
            .ToListAsync(cancellationToken);

        if (expiredKeys.Count > 0)
        {
            dbContext.SecurityKeys.RemoveRange(expiredKeys);
            _logger.LogInformation("Deleted {Count} expired RSA keys", expiredKeys.Count);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Cleanup task completed");
    }
}