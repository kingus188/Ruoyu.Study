namespace QuantumZhou.Identity.Database;

public static class IdentityConstants
{
    public const int BCryptWorkFactor = 11;

    public const int CallbackTimeoutSeconds = 2;

    public const int KeyRotationDays = 30;
    public const string MasterKeyInfo = "QuantumZhou.Identity.KeyProtection";
    public const string KeyProtectionLabel = "RSA-Private-Key-Encryption";
    public const string KeyEncryptLabel = "RSA-Private-Key-Encrypt";

    public const int CleanupIntervalHours = 24;

    public const string GrantTypePassword = "password";
    public const string GrantTypeSms = "sms";
    public const string GrantTypeWechat = "wechat_code";
    public const string GrantTypeRefreshToken = "refresh_token";

    public const string AuthMethodGateway = "Gateway";
    public const string AuthMethodPassword = "Password";
    public const string AuthMethodSms = "Sms";
    public const string AuthMethodWechat = "WeChat";
    public const string AuthMethodRefreshToken = "RefreshToken";

    public const string ClaimPermission = "Permission";
    public const string ClaimAuthMethod = "auth_method";

    public const int MaxUsernameLength = 100;
    public const int MaxPasswordHashLength = 256;
    public const int MaxAppIdLength = 100;
    public const int MaxAppSecretLength = 256;
    public const int MaxCallbackUrlLength = 500;
    public const int MaxRemarkLength = 500;
    public const int MaxKeyNameLength = 100;
    public const int MaxProviderNameLength = 100;
    public const int MaxProviderUserIdLength = 256;
    public const int MaxTokenValueLength = 128;
    public const int MaxRefreshTokenLength = 128;
    public const int MaxAppNameLength = 200;
    public const int MaxPublicKeyModulusLength = 2048;
    public const int MaxEncryptedKeyLength = 4096;
    public const int MaxEncryptionSaltLength = 256;

    public const int DefaultCallbackTtlSeconds = 3600;
}
