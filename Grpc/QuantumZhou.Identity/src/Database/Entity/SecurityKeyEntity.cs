namespace QuantumZhou.Identity.Database.Entity;

public class SecurityKeyEntity
{
    public Guid Id { get; set; }
    public string KeyId { get; set; } = string.Empty;
    public string PublicKeyExponent { get; set; } = string.Empty;
    public string PublicKeyModulus { get; set; } = string.Empty;
    /// <summary>
    /// 用 AES-GCM 加密后的私钥指数 (D)
    /// </summary>
    public string EncryptedPrivateKeyExponent { get; set; } = string.Empty;
    /// <summary>
    /// 用 AES-GCM 加密后的私钥模数 (P, Q 合并)
    /// </summary>
    public string EncryptedPrivateKeyParams { get; set; } = string.Empty;
    /// <summary>
    /// AES-GCM 加密用的盐值 (stored as part of nonce)
    /// </summary>
    public string EncryptionSalt { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool IsActive { get; set; } = true;
}
