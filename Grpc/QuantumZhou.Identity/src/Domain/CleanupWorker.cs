using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Repositories;

namespace QuantumZhou.Identity.Domain;

public class CleanupWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IKeyManager _keyManager;
    private readonly ILogger<CleanupWorker> _logger;
    private readonly TimeSpan _interval = TimeSpan.FromHours(IdentityConstants.CleanupIntervalHours);

    public CleanupWorker(IServiceProvider serviceProvider, IKeyManager keyManager, ILogger<CleanupWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _keyManager = keyManager;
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
        var refreshTokenRepo = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
        var appRegRepo = scope.ServiceProvider.GetRequiredService<IAppRegistrationRepository>();
        var securityKeyRepo = scope.ServiceProvider.GetRequiredService<ISecurityKeyRepository>();

        var deletedTokens = await refreshTokenRepo.RemoveExpiredAndRevokedAsync();
        if (deletedTokens > 0)
        {
            _logger.LogInformation("Deleted {Count} expired/revoked refresh tokens", deletedTokens);
        }

        var expiredApps = await scope.ServiceProvider.GetRequiredService<IdentityDbContext>()
            .AppRegistrations
            .Where(a => a.CallbackExpiresAt.HasValue && a.CallbackExpiresAt < DateTime.UtcNow && a.IsActive)
            .ToListAsync(cancellationToken);

        if (expiredApps.Count > 0)
        {
            foreach (var registration in expiredApps)
            {
                registration.IsActive = false;
            }
            await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Deactivated {Count} expired app registrations", expiredApps.Count);
        }

        await securityKeyRepo.RemoveExpiredInactiveAsync();

        if (_keyManager.NeedsKeyRotation())
        {
            _keyManager.RotateKey();
        }

        _logger.LogInformation("Cleanup task completed");
    }
}
