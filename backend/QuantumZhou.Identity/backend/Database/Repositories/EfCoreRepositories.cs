using Microsoft.EntityFrameworkCore;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;

namespace QuantumZhou.Identity.Database.Repositories;

public class AccountRepository : IAccountRepository
{
    private readonly IdentityDbContext _dbContext;

    public AccountRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<AccountEntity?> GetByIdAsync(Guid id)
    {
        return await _dbContext.Accounts.FirstOrDefaultAsync(a => a.Id == id);
    }

    public async Task<AccountEntity?> GetByLoginProviderAsync(string providerName, string providerUserId)
    {
        var userLogin = await _dbContext.UserLogins
            .FirstOrDefaultAsync(l => l.ProviderName == providerName && l.ProviderUserId == providerUserId);
        if (userLogin == null) return null;
        return await _dbContext.Accounts.FirstOrDefaultAsync(a => a.Id == userLogin.AccountId);
    }

    public async Task<AccountEntity?> GetByPasswordCredentialUsernameAsync(string username)
    {
        var credential = await _dbContext.PasswordCredentials
            .FirstOrDefaultAsync(c => c.Username == username);
        if (credential == null) return null;
        return await _dbContext.Accounts.FirstOrDefaultAsync(a => a.Id == credential.AccountId);
    }

    public Task AddAsync(AccountEntity account)
    {
        _dbContext.Accounts.Add(account);
        return Task.CompletedTask;
    }

    public Task<AccountEntity> CreateDefaultAccountAsync()
    {
        var account = new AccountEntity
        {
            Id = Guid.NewGuid(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        _dbContext.Accounts.Add(account);
        return Task.FromResult(account);
    }

    public Task UpdateAsync(AccountEntity account)
    {
        _dbContext.Accounts.Update(account);
        return Task.CompletedTask;
    }
}

public class PasswordCredentialRepository : IPasswordCredentialRepository
{
    private readonly IdentityDbContext _dbContext;

    public PasswordCredentialRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PasswordCredentialEntity?> GetByUsernameAsync(string username)
    {
        return await _dbContext.PasswordCredentials
            .FirstOrDefaultAsync(c => c.Username == username);
    }

    public async Task<PasswordCredentialEntity?> GetByAccountIdAsync(Guid accountId)
    {
        return await _dbContext.PasswordCredentials
            .FirstOrDefaultAsync(c => c.AccountId == accountId);
    }

    public Task AddAsync(PasswordCredentialEntity credential)
    {
        _dbContext.PasswordCredentials.Add(credential);
        return Task.CompletedTask;
    }

    public async Task<bool> ExistsByUsernameAsync(string username)
    {
        return await _dbContext.PasswordCredentials.AnyAsync(c => c.Username == username);
    }
}

public class UserLoginRepository : IUserLoginRepository
{
    private readonly IdentityDbContext _dbContext;

    public UserLoginRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<UserLoginEntity?> GetByProviderAsync(string providerName, string providerUserId)
    {
        return await _dbContext.UserLogins
            .FirstOrDefaultAsync(l => l.ProviderName == providerName && l.ProviderUserId == providerUserId);
    }

    public async Task<UserLoginEntity?> GetBySmsPhoneAsync(string phone)
    {
        return await _dbContext.UserLogins
            .FirstOrDefaultAsync(l => l.ProviderName == IdentityConstants.AuthMethodSms && l.ProviderUserId == phone);
    }

    public Task AddAsync(UserLoginEntity userLogin)
    {
        _dbContext.UserLogins.Add(userLogin);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(UserLoginEntity userLogin)
    {
        _dbContext.UserLogins.Remove(userLogin);
        return Task.CompletedTask;
    }

    public async Task<List<UserLoginEntity>> GetByAccountIdAsync(Guid accountId)
    {
        return await _dbContext.UserLogins
            .Where(l => l.AccountId == accountId)
            .ToListAsync();
    }
}

public class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly IdentityDbContext _dbContext;

    public RefreshTokenRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<RefreshTokenEntity?> GetByTokenValueAsync(string tokenValue)
    {
        return await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(r => r.TokenValue == tokenValue);
    }

    public Task AddAsync(RefreshTokenEntity refreshToken)
    {
        _dbContext.RefreshTokens.Add(refreshToken);
        return Task.CompletedTask;
    }

    public Task RemoveRangeAsync(IEnumerable<RefreshTokenEntity> tokens)
    {
        _dbContext.RefreshTokens.RemoveRange(tokens);
        return Task.CompletedTask;
    }

    public async Task<int> RemoveExpiredAndRevokedAsync()
    {
        var now = DateTime.UtcNow;
        var tokensToRemove = await _dbContext.RefreshTokens
            .Where(r => r.IsRevoked || r.ExpiresAt < now)
            .ToListAsync();

        if (tokensToRemove.Count == 0) return 0;

        _dbContext.RefreshTokens.RemoveRange(tokensToRemove);
        return await _dbContext.SaveChangesAsync();
    }
}

public class AppRegistrationRepository : IAppRegistrationRepository
{
    private readonly IdentityDbContext _dbContext;

    public AppRegistrationRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<AppRegistrationEntity?> GetByAppIdAsync(string appId)
    {
        return await _dbContext.AppRegistrations.FirstOrDefaultAsync(a => a.AppId == appId);
    }

    public Task AddAsync(AppRegistrationEntity app)
    {
        _dbContext.AppRegistrations.Add(app);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(AppRegistrationEntity app)
    {
        _dbContext.AppRegistrations.Remove(app);
        return Task.CompletedTask;
    }

    public async Task<int> DeactivateExpiredCallbacksAsync(DateTime utcNow)
    {
        var expiredApps = await _dbContext.AppRegistrations
            .Where(a => a.CallbackExpiresAt.HasValue && a.CallbackExpiresAt < utcNow && a.IsActive)
            .ToListAsync();

        if (expiredApps.Count == 0) return 0;

        foreach (var registration in expiredApps)
        {
            registration.IsActive = false;
        }

        await _dbContext.SaveChangesAsync();
        return expiredApps.Count;
    }
}

public class SecurityKeyRepository : ISecurityKeyRepository
{
    private readonly IdentityDbContext _dbContext;

    public SecurityKeyRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<SecurityKeyEntity?> GetActiveKeyAsync()
    {
        return await _dbContext.SecurityKeys
            .Where(k => k.IsActive && k.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(k => k.CreatedAt)
            .FirstOrDefaultAsync();
    }

    public async Task<SecurityKeyEntity?> GetLatestKeyAsync()
    {
        return await _dbContext.SecurityKeys
            .OrderByDescending(k => k.CreatedAt)
            .FirstOrDefaultAsync();
    }

    public Task AddAsync(SecurityKeyEntity key)
    {
        _dbContext.SecurityKeys.Add(key);
        return Task.CompletedTask;
    }

    public Task RemoveRangeAsync(IEnumerable<SecurityKeyEntity> keys)
    {
        _dbContext.SecurityKeys.RemoveRange(keys);
        return Task.CompletedTask;
    }

    public async Task RemoveExpiredInactiveAsync()
    {
        var now = DateTime.UtcNow;
        var keysToRemove = await _dbContext.SecurityKeys
            .Where(k => k.ExpiresAt < now && !k.IsActive)
            .ToListAsync();

        if (keysToRemove.Count == 0) return;

        _dbContext.SecurityKeys.RemoveRange(keysToRemove);
        await _dbContext.SaveChangesAsync();
    }
}

public class OtpRepository : IOtpRepository
{
    private readonly IdentityDbContext _dbContext;

    public OtpRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<OtpEntity?> GetByPhoneAsync(string phone)
    {
        return await _dbContext.Otps.FirstOrDefaultAsync(o => o.Phone == phone);
    }

    public Task AddAsync(OtpEntity otp)
    {
        _dbContext.Otps.Add(otp);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(OtpEntity otp)
    {
        _dbContext.Otps.Remove(otp);
        return Task.CompletedTask;
    }
}

public class LoginAttemptRepository : ILoginAttemptRepository
{
    private readonly IdentityDbContext _dbContext;

    public LoginAttemptRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<LoginAttemptEntity?> GetByUsernameAsync(string username)
    {
        return await _dbContext.LoginAttempts
            .FirstOrDefaultAsync(l => l.Username == username);
    }

    public Task AddAsync(LoginAttemptEntity loginAttempt)
    {
        _dbContext.LoginAttempts.Add(loginAttempt);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(LoginAttemptEntity loginAttempt)
    {
        _dbContext.LoginAttempts.Remove(loginAttempt);
        return Task.CompletedTask;
    }

    public async Task RemoveExpiredAsync(DateTimeOffset cutoff)
    {
        var all = await _dbContext.LoginAttempts.ToListAsync();
        var expired = all.Where(l => l.LastAttemptAt < cutoff).ToList();

        if (expired.Count > 0)
        {
            _dbContext.LoginAttempts.RemoveRange(expired);
            await _dbContext.SaveChangesAsync();
        }
    }
}

public class LoginHistoryRepository : ILoginHistoryRepository
{
    private readonly IdentityDbContext _dbContext;

    public LoginHistoryRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task AddAsync(LoginHistoryEntity loginHistory)
    {
        _dbContext.LoginHistories.Add(loginHistory);
        return Task.CompletedTask;
    }

    public async Task<List<LoginHistoryEntity>> GetByAccountIdAsync(Guid accountId, int pageSize, int skip)
    {
        return await _dbContext.LoginHistories
            .Where(h => h.AccountId == accountId)
            .OrderByDescending(h => h.CreatedAt)
            .Skip(skip)
            .Take(pageSize)
            .ToListAsync();
    }

    public async Task<int> RemoveOlderThanAsync(DateTimeOffset cutoff)
    {
        var all = await _dbContext.LoginHistories.ToListAsync();
        var old = all.Where(h => h.CreatedAt < cutoff).ToList();

        if (old.Count == 0) return 0;

        _dbContext.LoginHistories.RemoveRange(old);
        await _dbContext.SaveChangesAsync();
        return old.Count;
    }
}

public class AuditLogRepository : IAuditLogRepository
{
    private readonly IdentityDbContext _dbContext;

    public AuditLogRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task AddAsync(AuditLogEntity auditLog)
    {
        _dbContext.AuditLogs.Add(auditLog);
        return Task.CompletedTask;
    }

    public async Task<List<AuditLogEntity>> QueryAsync(string? action, string? targetType, string? targetId, Guid? actorId, int pageSize, int skip)
    {
        var query = _dbContext.AuditLogs.AsQueryable();

        if (!string.IsNullOrEmpty(action))
            query = query.Where(a => a.Action == action);

        if (!string.IsNullOrEmpty(targetType))
            query = query.Where(a => a.TargetType == targetType);

        if (!string.IsNullOrEmpty(targetId))
            query = query.Where(a => a.TargetId == targetId);

        if (actorId.HasValue)
            query = query.Where(a => a.ActorId == actorId.Value);

        return await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip(skip)
            .Take(pageSize)
            .ToListAsync();
    }

    public async Task<int> RemoveOlderThanAsync(DateTimeOffset cutoff)
    {
        var all = await _dbContext.AuditLogs.ToListAsync();
        var old = all.Where(a => a.CreatedAt < cutoff).ToList();

        if (old.Count == 0) return 0;

        _dbContext.AuditLogs.RemoveRange(old);
        await _dbContext.SaveChangesAsync();
        return old.Count;
    }
}

public class EfCoreUnitOfWork : IUnitOfWork
{
    private readonly IdentityDbContext _dbContext;

    public EfCoreUnitOfWork(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
