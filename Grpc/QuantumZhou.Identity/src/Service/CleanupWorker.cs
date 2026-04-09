using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;

namespace QuantumZhou.Identity.Service;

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
        _logger.LogInformation("清理后台服务已启动");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CleanupExpiredDataAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "清理任务执行失败");
            }

            await Task.Delay(_interval, stoppingToken);
        }
    }

    private async Task CleanupExpiredDataAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("开始清理过期数据...");

        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();

        var expiredRefreshTokens = await dbContext.RefreshTokens
            .Where(r => r.IsRevoked || r.ExpiresAt < DateTime.UtcNow)
            .ToListAsync(cancellationToken);

        if (expiredRefreshTokens.Count > 0)
        {
            dbContext.RefreshTokens.RemoveRange(expiredRefreshTokens);
            _logger.LogInformation("删除 {Count} 条过期刷新令牌", expiredRefreshTokens.Count);
        }

        var expiredAppRegistrations = await dbContext.AppRegistrations
            .Where(a => a.ExpiresAt.HasValue && a.ExpiresAt < DateTime.UtcNow)
            .ToListAsync(cancellationToken);

        if (expiredAppRegistrations.Count > 0)
        {
            dbContext.AppRegistrations.RemoveRange(expiredAppRegistrations);
            _logger.LogInformation("删除 {Count} 条过期应用注册", expiredAppRegistrations.Count);
        }

        var expiredKeys = await dbContext.SecurityKeys
            .Where(k => k.ExpiresAt < DateTime.UtcNow && !k.IsActive)
            .ToListAsync(cancellationToken);

        if (expiredKeys.Count > 0)
        {
            dbContext.SecurityKeys.RemoveRange(expiredKeys);
            _logger.LogInformation("删除 {Count} 条过期 RSA 密钥", expiredKeys.Count);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("清理任务完成");
    }
}
