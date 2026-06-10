# RSA 密钥管理 — 设计说明 (DESIGN)

## 文件结构

```
backend/Domain/KeyManager.cs
backend/Host/Program.cs (JWKS 端点配置)
```

## 关键接口签名

```csharp
public interface IKeyManager {
    RsaSecurityKey GetCurrentKey();
    Task<bool> NeedsKeyRotationAsync();
    Task RotateKeyAsync();
    Task InitializationCompleted { get; }
}
```

## 依赖的数据库表

- [security_keys](../../database/tables/security_keys.md)

## 加密流程

```
Master Key (RSA_MASTER_KEY or file)
    │
    ▼ HKDF(SHA256, masterKey, salt, label)
AES-256 Key
    │
    ▼ AES-GCM(nonce, plaintext=pkcs8PrivateKey)
nonce + tag + ciphertext → Base64 → EncryptedPrivateKeyParams
```
