using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;

namespace QuantumZhou.Identity.Service;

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
        // Use HKDF to derive a consistent 256-bit key from the provided master key
        // Signature: DeriveKey(HashAlgorithmName, byte[] ikm, int outputSize, byte[]? salt, byte[]? info)
        return HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            Encoding.UTF8.GetBytes(envKey),
            32,
            Encoding.UTF8.GetBytes("QuantumZhou.Identity.KeyProtection"),
            Encoding.UTF8.GetBytes("RSA-Private-Key-Encryption"));
    }

    private IdentityDbContext CreateDbContext()
    {
        var scope = _scopeFactory.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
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
        using var dbContext = CreateDbContext();
        var keyEntity = dbContext.SecurityKeys
            .OrderByDescending(k => k.CreatedAt)
            .FirstOrDefault();

        if (keyEntity == null) return true;

        return keyEntity.ExpiresAt < DateTime.UtcNow;
    }

    private RsaSecurityKey LoadOrCreateKey()
    {
        using var dbContext = CreateDbContext();
        var keyEntity = dbContext.SecurityKeys
            .Where(k => k.IsActive && k.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(k => k.CreatedAt)
            .FirstOrDefault();

        if (keyEntity != null)
        {
            _logger.LogInformation("从数据库加载 RSA 密钥，KeyId: {KeyId}", keyEntity.KeyId);
            return LoadKeyFromEntity(keyEntity);
        }

        return GenerateAndSaveNewKey();
    }

    private RsaSecurityKey GenerateAndSaveNewKey()
    {
        lock (_keyLock)
        {
            using var dbContext = CreateDbContext();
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

            // Encrypt private key components before storage
            var (encryptedD, encryptedPq, salt) = EncryptPrivateKey(parameters.D!, parameters.P!, parameters.Q!);

            var keyEntity = new SecurityKeyEntity
            {
                Id = Guid.NewGuid(),
                KeyId = Guid.NewGuid().ToString(),
                PublicKeyExponent = Convert.ToBase64String(parameters.Exponent!),
                PublicKeyModulus = Convert.ToBase64String(parameters.Modulus!),
                EncryptedPrivateKeyExponent = encryptedD,
                EncryptedPrivateKeyParams = encryptedPq,
                EncryptionSalt = salt,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(30),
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

    private (string encryptedD, string encryptedPq, string salt) EncryptPrivateKey(byte[] d, byte[] p, byte[] q)
    {
        var salt = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        var saltBytes = Convert.FromBase64String(salt);

        // Derive encryption key from master key + salt using HKDF
        // Signature: DeriveKey(HashAlgorithmName, byte[] ikm, int outputSize, byte[]? salt, byte[]? info)
        var encryptKey = HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            _masterKey,
            32,
            saltBytes,
            Encoding.UTF8.GetBytes("RSA-Private-Key-Encrypt"));

        using var aes = new AesGcm(encryptKey, AesGcm.NonceByteSizes.MaxSize);
        var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
        var tagSize = AesGcm.TagByteSizes.MaxSize;

        // Encrypt D
        var dCiphertext = new byte[d.Length];
        var dTag = new byte[tagSize];
        aes.Encrypt(nonce, d, dCiphertext, dTag);
        var encryptedD = Convert.ToBase64String(nonce.Concat(dTag).Concat(dCiphertext).ToArray());

        // Encrypt P and Q together
        var pq = new byte[p.Length + q.Length];
        Buffer.BlockCopy(p, 0, pq, 0, p.Length);
        Buffer.BlockCopy(q, 0, pq, p.Length, q.Length);
        var pqCiphertext = new byte[pq.Length];
        var pqTag = new byte[tagSize];
        aes.Encrypt(nonce, pq, pqCiphertext, pqTag);
        var encryptedPq = Convert.ToBase64String(nonce.Concat(pqTag).Concat(pqCiphertext).ToArray());

        return (encryptedD, encryptedPq, salt);
    }

    private RSAParameters DecryptPrivateKey(string encryptedD, string encryptedPq, string salt)
    {
        var saltBytes = Convert.FromBase64String(salt);
        // Signature: DeriveKey(HashAlgorithmName, byte[] ikm, int outputSize, byte[]? salt, byte[]? info)
        var encryptKey = HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            _masterKey,
            32,
            saltBytes,
            Encoding.UTF8.GetBytes("RSA-Private-Key-Encrypt"));

        using var aes = new AesGcm(encryptKey, AesGcm.NonceByteSizes.MaxSize);

        // Decrypt D
        var dCiphertextBytes = Convert.FromBase64String(encryptedD);
        var nonceSize = AesGcm.NonceByteSizes.MaxSize;
        var tagSize = AesGcm.TagByteSizes.MaxSize;
        var nonce = dCiphertextBytes.AsSpan(0, nonceSize);
        var dTag = dCiphertextBytes.AsSpan(nonceSize, tagSize);
        var dCiphertext = dCiphertextBytes.AsSpan(nonceSize + tagSize);
        var d = new byte[dCiphertext.Length];
        aes.Decrypt(nonce, dCiphertext, dTag, d);

        // Decrypt P and Q
        var pqCiphertextBytes = Convert.FromBase64String(encryptedPq);
        var pqNonce = pqCiphertextBytes.AsSpan(0, nonceSize);
        var pqTag = pqCiphertextBytes.AsSpan(nonceSize, tagSize);
        var pqCiphertext = pqCiphertextBytes.AsSpan(nonceSize + tagSize);
        var pq = new byte[pqCiphertext.Length];
        aes.Decrypt(pqNonce, pqCiphertext, pqTag, pq);

        var pLength = pq.Length / 2;
        var p = pq.AsSpan(0, pLength).ToArray();
        var q = pq.AsSpan(pLength).ToArray();

        return new RSAParameters
        {
            D = d,
            P = p,
            Q = q
        };
    }

    private RsaSecurityKey LoadKeyFromEntity(SecurityKeyEntity entity)
    {
        var privateParams = DecryptPrivateKey(
            entity.EncryptedPrivateKeyExponent,
            entity.EncryptedPrivateKeyParams,
            entity.EncryptionSalt);

        var parameters = new RSAParameters
        {
            Exponent = Convert.FromBase64String(entity.PublicKeyExponent),
            Modulus = Convert.FromBase64String(entity.PublicKeyModulus),
            D = privateParams.D,
            P = privateParams.P,
            Q = privateParams.Q
        };

        return new RsaSecurityKey(parameters) { KeyId = entity.KeyId };
    }
}
