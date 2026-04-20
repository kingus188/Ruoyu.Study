using QuantumZhou.Identity.Database.Entity;

namespace QuantumZhou.Identity.Database.Repositories;

public interface IAccountRepository
{
    Task<AccountEntity?> GetByIdAsync(Guid id);
    Task<AccountEntity?> GetByLoginProviderAsync(string providerName, string providerUserId);
    Task<AccountEntity?> GetByPasswordCredentialUsernameAsync(string username);
    Task AddAsync(AccountEntity account);
    Task<AccountEntity> CreateDefaultAccountAsync();
}

public interface IPasswordCredentialRepository
{
    Task<PasswordCredentialEntity?> GetByUsernameAsync(string username);
    Task AddAsync(PasswordCredentialEntity credential);
    Task<bool> ExistsByUsernameAsync(string username);
}

public interface IUserLoginRepository
{
    Task<UserLoginEntity?> GetByProviderAsync(string providerName, string providerUserId);
    Task AddAsync(UserLoginEntity userLogin);
    Task RemoveAsync(UserLoginEntity userLogin);
    Task<List<UserLoginEntity>> GetByAccountIdAsync(Guid accountId);
}

public interface IRefreshTokenRepository
{
    Task<RefreshTokenEntity?> GetByTokenValueAsync(string tokenValue);
    Task AddAsync(RefreshTokenEntity refreshToken);
    Task RemoveRangeAsync(IEnumerable<RefreshTokenEntity> tokens);
    Task<int> RemoveExpiredAndRevokedAsync();
}

public interface IAppRegistrationRepository
{
    Task<AppRegistrationEntity?> GetByAppIdAsync(string appId);
    Task AddAsync(AppRegistrationEntity app);
}

public interface ISecurityKeyRepository
{
    Task<SecurityKeyEntity?> GetActiveKeyAsync();
    Task<SecurityKeyEntity?> GetLatestKeyAsync();
    Task AddAsync(SecurityKeyEntity key);
    Task RemoveRangeAsync(IEnumerable<SecurityKeyEntity> keys);
    Task RemoveExpiredInactiveAsync();
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
