namespace QuantumZhou.Identity.Database.Entity;

/// <summary>
/// Refresh token for obtaining new access tokens without re-authentication.
/// Stored in database to support revocation (logout/ban).
/// This is a random string (not a JWT) - must be validated against the database.
/// </summary>
public class RefreshTokenEntity
{
    public Guid Id { get; set; }

    /// <summary>The account this token belongs to.</summary>
    public Guid AccountId { get; set; }

    /// <summary>The refresh token value (Base64 random string, not a JWT).</summary>
    public string TokenValue { get; set; } = string.Empty;

    /// <summary>When this token expires.</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>When this token was created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Whether this token has been revoked (manual logout or account anomaly).</summary>
    public bool IsRevoked { get; set; }
}