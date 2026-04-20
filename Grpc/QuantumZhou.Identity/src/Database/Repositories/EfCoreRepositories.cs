using Microsoft.EntityFrameworkCore;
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

    public async Task AddAsync(AccountEntity account)
    {
        _dbContext.Accounts.Add(account);
        await _dbContext.SaveChangesAsync();
    }

    public async Task<AccountEntity> CreateDefaultAccountAsync()
    {
        var account = new AccountEntity
        {
            Id = Guid.NewGuid(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        _dbContext.Accounts.Add(account);
        await _dbContext.SaveChangesAsync();
        return account;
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

    public async Task AddAsync(PasswordCredentialEntity credential)
    {
        _dbContext.PasswordCredentials.Add(credential);
        await _dbContext.SaveChangesAsync();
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

    public async Task AddAsync(UserLoginEntity userLogin)
    {
        _dbContext.UserLogins.Add(userLogin);
        await _dbContext.SaveChangesAsync();
    }

    public async Task RemoveAsync(UserLoginEntity userLogin)
    {
        _dbContext.UserLogins.Remove(userLogin);
        await _dbContext.SaveChangesAsync();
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

    public async Task AddAsync(RefreshTokenEntity refreshToken)
    {
        _dbContext.RefreshTokens.Add(refreshToken);
        await _dbContext.SaveChangesAsync();
    }

    public async Task RemoveRangeAsync(IEnumerable<RefreshTokenEntity> tokens)
    {
        _dbContext.RefreshTokens.RemoveRange(tokens);
        await _dbContext.SaveChangesAsync();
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

    public async Task AddAsync(AppRegistrationEntity app)
    {
        _dbContext.AppRegistrations.Add(app);
        await _dbContext.SaveChangesAsync();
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

    public async Task AddAsync(SecurityKeyEntity key)
    {
        _dbContext.SecurityKeys.Add(key);
        await _dbContext.SaveChangesAsync();
    }

    public async Task RemoveRangeAsync(IEnumerable<SecurityKeyEntity> keys)
    {
        _dbContext.SecurityKeys.RemoveRange(keys);
        await _dbContext.SaveChangesAsync();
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
