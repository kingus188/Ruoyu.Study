using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;

namespace QuantumZhou.Identity.Domain;

public interface IKeyManager
{
    RsaSecurityKey GetCurrentKey();
    bool NeedsKeyRotation();
}

public class KeyManager : IKeyManager
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<KeyManager> _logger;
    private readonly byte[] _masterKey;
    private RsaSecurityKey _currentKey;
    private readonly object _keyLock = new();

    public KeyManager(IServiceScopeFactory scopeFactory, ILogger<KeyManager> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _masterKey = GetMasterKey();
        _currentKey = LoadOrCreateKey();
    }

    private static byte[] GetMasterKey()
    {
        var envKey = Environment.GetEnvironmentVariable("RSA_MASTER_KEY");
        if (string.IsNullOrEmpty(envKey))
        {
            throw new InvalidOperationException("RSA_MASTER_KEY environment variable must be set for production deployment");
        }
        return HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            Encoding.UTF8.GetBytes(envKey),
            32,
            Encoding.UTF8.GetBytes(IdentityConstants.MasterKeyInfo),
            Encoding.UTF8.GetBytes(IdentityConstants.KeyProtectionLabel));
    }

    public RsaSecurityKey GetCurrentKey()
    {
        lock (_keyLock)
        {
            return _currentKey;
        }
    }

    public bool NeedsKeyRotation()
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var keyEntity = dbContext.SecurityKeys
            .OrderByDescending(k => k.CreatedAt)
            .FirstOrDefault();

        if (keyEntity == null) return true;

        return keyEntity.ExpiresAt < DateTime.UtcNow;
    }

    private RsaSecurityKey LoadOrCreateKey()
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var keyEntity = dbContext.SecurityKeys
            .Where(k => k.IsActive && k.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(k => k.CreatedAt)
            .FirstOrDefault();

        if (keyEntity != null)
        {
            _logger.LogInformation("从数据库加载 RSA 密钥，KeyId: {KeyId}", keyEntity.KeyId);
            return LoadKeyFromEntity(keyEntity);
        }

        return GenerateAndSaveNewKey(scope);
    }

    private RsaSecurityKey GenerateAndSaveNewKey(IServiceScope scope)
    {
        lock (_keyLock)
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var existingKey = dbContext.SecurityKeys
                .Where(k => k.IsActive && k.ExpiresAt > DateTime.UtcNow)
                .FirstOrDefault();

            if (existingKey != null)
            {
                return LoadKeyFromEntity(existingKey);
            }

            _logger.LogInformation("生成新的 RSA 密钥对");

            using var rsa = RSA.Create(2048);
            var parameters = rsa.ExportParameters(true);

            var pkcs8 = rsa.ExportPkcs8PrivateKey();
            var (encryptedKey, salt) = EncryptPrivateKey(pkcs8);

            var keyEntity = new SecurityKeyEntity
            {
                Id = Guid.NewGuid(),
                KeyId = Guid.NewGuid().ToString(),
                PublicKeyExponent = Convert.ToBase64String(parameters.Exponent!),
                PublicKeyModulus = Convert.ToBase64String(parameters.Modulus!),
                EncryptedPrivateKeyExponent = string.Empty,
                EncryptedPrivateKeyParams = encryptedKey,
                EncryptionSalt = salt,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(IdentityConstants.KeyRotationDays),
                IsActive = true
            };

            dbContext.SecurityKeys.Add(keyEntity);
            dbContext.SaveChanges();

            _logger.LogInformation("RSA 私钥已加密存储，KeyId: {KeyId}", keyEntity.KeyId);

            var key = new RsaSecurityKey(parameters)
            {
                KeyId = keyEntity.KeyId
            };

            _currentKey = key;
            return key;
        }
    }

    private (string encryptedKey, string salt) EncryptPrivateKey(byte[] pkcs8PrivateKey)
    {
        var salt = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        var saltBytes = Convert.FromBase64String(salt);

        var encryptKey = HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            _masterKey,
            32,
            saltBytes,
            Encoding.UTF8.GetBytes(IdentityConstants.KeyEncryptLabel));

        using var aes = new AesGcm(encryptKey, AesGcm.NonceByteSizes.MaxSize);
        var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
        var tagSize = AesGcm.TagByteSizes.MaxSize;

        var ciphertext = new byte[pkcs8PrivateKey.Length];
        var tag = new byte[tagSize];
        aes.Encrypt(nonce, pkcs8PrivateKey, ciphertext, tag);

        var encryptedKey = Convert.ToBase64String(nonce.Concat(tag).Concat(ciphertext).ToArray());

        return (encryptedKey, salt);
    }

    private byte[] DecryptPrivateKey(string encryptedKey, string salt)
    {
        var saltBytes = Convert.FromBase64String(salt);
        var encryptKey = HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            _masterKey,
            32,
            saltBytes,
            Encoding.UTF8.GetBytes(IdentityConstants.KeyEncryptLabel));

        using var aes = new AesGcm(encryptKey, AesGcm.NonceByteSizes.MaxSize);

        var ciphertextBytes = Convert.FromBase64String(encryptedKey);
        var nonceSize = AesGcm.NonceByteSizes.MaxSize;
        var tagSize = AesGcm.TagByteSizes.MaxSize;

        var nonce = ciphertextBytes.AsSpan(0, nonceSize);
        var tag = ciphertextBytes.AsSpan(nonceSize, tagSize);
        var ciphertext = ciphertextBytes.AsSpan(nonceSize + tagSize);

        var plaintext = new byte[ciphertext.Length];
        aes.Decrypt(nonce, ciphertext, tag, plaintext);

        return plaintext;
    }

    private RsaSecurityKey LoadKeyFromEntity(SecurityKeyEntity entity)
    {
        var pkcs8PrivateKey = DecryptPrivateKey(
            entity.EncryptedPrivateKeyParams,
            entity.EncryptionSalt);

        var rsa = RSA.Create();
        rsa.ImportPkcs8PrivateKey(pkcs8PrivateKey, out _);

        return new RsaSecurityKey(rsa) { KeyId = entity.KeyId };
    }
}