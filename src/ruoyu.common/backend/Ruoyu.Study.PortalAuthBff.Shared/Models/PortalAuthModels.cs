using System.Text.Json.Serialization;

namespace Ruoyu.Study.PortalAuthBff.Shared.Models;

/// <summary>
/// Configuration for the shared <c>EnumOptionsController</c>.
/// Registered via <c>services.Configure&lt;EnumOptionsSettings&gt;(...)</c> in each portal's Program.cs.
/// </summary>
public class EnumOptionsSettings
{
    /// <summary>
    /// When true, the response includes a <c>classifications</c> group (user_portal only).
    /// Default false matches teacher_portal / assistant_portal behavior.
    /// </summary>
    public bool IncludeClassifications { get; set; } = false;

    /// <summary>
    /// When true, grade display names use <c>GradeConstants.FullDisplayNames</c> (e.g. "小学一年级");
    /// when false, they use <c>GradeConstants.DisplayNames</c> (e.g. "一年级").
    /// Default false matches teacher_portal / assistant_portal behavior; user_portal sets this to true
    /// to preserve its original response data.
    /// </summary>
    public bool UseFullGradeDisplayNames { get; set; } = false;
}

/// <summary>
/// Request body for <c>POST api/student/set-default</c>.
/// </summary>
public class SetDefaultStudentRequest
{
    public string StudentId { get; set; } = string.Empty;
}

/// <summary>
/// Student summary returned by <c>IStudentInfoFetcher</c> and embedded in each portal's
/// login response. Field set matches the per-portal <c>StudentInfo</c> classes that this replaces.
/// </summary>
public class StudentInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}

/// <summary>
/// Single enum option row returned by <c>GET api/enum-options</c>.
/// </summary>
public sealed record EnumOption(int Value, string Name, string DisplayName);

// ========== P1: Identity SMS service ==========

/// <summary>
/// Configuration for the shared <c>IIdentitySmsService</c> and <c>IIdentityTokenExchange</c>.
/// Bound from <c>IdentityService</c> configuration section in each portal's Program.cs.
/// </summary>
public class IdentitySmsSettings
{
    public string Authority { get; set; } = string.Empty;
    public string AppId { get; set; } = string.Empty;
    public string AppSecret { get; set; } = string.Empty;
}

/// <summary>
/// Result of sending an SMS code via the Identity service.
/// Returned by <c>IIdentitySmsService.SendAsync</c>.
/// </summary>
public sealed record IdentitySmsResult(bool Success, string? ErrorMessage = null, IdentitySmsFailureReason? Reason = null);

/// <summary>
/// Wire-format response body from Identity <c>POST /api/auth/sms-code</c>.
/// Used internally by <c>IdentitySmsService</c> for deserialization.
/// </summary>
public class IdentitySmsCodeResponse
{
    [JsonIgnore]
    public IdentitySmsFailureReason? Reason { get; set; }
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

// ========== P1: Identity token exchange ==========

/// <summary>
/// Input to <c>IIdentityTokenExchange.ExchangeAsync</c>.
/// Use the grant-specific factories for new callers. The four-argument constructor
/// remains compatible with existing SMS and SSO callers; ambiguous inputs are rejected
/// by the exchange before HTTP is sent.
/// <c>ClientType</c> identifies the calling portal ("user"/"teacher"/"assistant").
/// </summary>
public sealed record IdentityTokenRequest(
    string Phone,
    string? SmsCode,
    string? RefreshToken,
    string ClientType)
{
    public IdentityTokenGrant Grant { get; init; } = !string.IsNullOrWhiteSpace(SmsCode)
        ? IdentityTokenGrant.Sms
        : IdentityTokenGrant.RefreshToken;
    public string? Username { get; init; }
    public string? Password { get; init; }

    public static IdentityTokenRequest ForPassword(string username, string password, string clientType) =>
        new(string.Empty, null, null, clientType)
        {
            Grant = IdentityTokenGrant.Password,
            Username = username,
            Password = password
        };

    public static IdentityTokenRequest ForSms(string phone, string code, string clientType) =>
        new(phone, code, null, clientType) { Grant = IdentityTokenGrant.Sms };

    public static IdentityTokenRequest ForRefreshToken(string refreshToken, string clientType) =>
        new(string.Empty, null, refreshToken, clientType) { Grant = IdentityTokenGrant.RefreshToken };

    // Record-generated ToString would expose credentials if a caller logs the request.
    public override string ToString() => $"IdentityTokenRequest {{ Grant = {Grant} }}";
}

/// <summary>
/// Output of <c>IIdentityTokenExchange.ExchangeAsync</c>.
/// Doubles as the wire-format response body from Identity <c>POST /api/auth/token</c>
/// (property names serialize to camelCase matching the Identity contract).
/// On HTTP-level failure the implementation throws <see cref="HttpRequestException"/>;
/// on business failure <c>Success</c> is false and <c>Message</c> carries the reason.
/// </summary>
public sealed record IdentityTokenResponse
{
    [JsonIgnore]
    public IdentitySmsFailureReason? Reason { get; init; }
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? AccessToken { get; init; }
    public string? RefreshToken { get; init; }
    public long ExpiresIn { get; init; }
    public long ExpiresAt { get; init; }
    public IdentityUserInfo? UserInfo { get; init; }
    /// <summary>Populated on HTTP/empty-response failures (not set on business failures).</summary>
    public string? ErrorMessage { get; init; }
}

/// <summary>
/// User info embedded in <see cref="IdentityTokenResponse"/>. Matches the Identity
/// <c>POST /api/auth/token</c> response <c>userInfo</c> object.
/// </summary>
public class IdentityUserInfo
{
    public string UserId { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string AuthMethod { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = new();
    public List<string> Permissions { get; set; } = new();
}

// ========== P1: Portal SSO controller base DTOs ==========

/// <summary>Authenticated JSON body for a Portal switch.</summary>
public sealed record SsoRequest(string RefreshToken);

/// <summary>Anonymous JSON body for renewing this Portal's own browser session.</summary>
public sealed record SessionRefreshRequest(string? RefreshToken);

/// <summary>
/// Request body for <c>POST api/auth/callback</c>. Identity posts <c>user_id</c>
/// (snake_case); the additional fields are reserved for future use.
/// </summary>
public class CallbackRequest
{
    [JsonPropertyName("user_id")]
    public string UserId { get; set; } = string.Empty;

    public string? Phone { get; set; }
    public string? Code { get; set; }
    public string? Origin { get; set; }
}

/// <summary>Response body for <c>POST api/auth/callback</c>.</summary>
public class CallbackResponse
{
    [JsonPropertyName("roles")]
    public List<string> Roles { get; set; } = [];

    [JsonPropertyName("permissions")]
    public List<string>? Permissions { get; set; }

    [JsonPropertyName("custom_claims")]
    public Dictionary<string, string>? CustomClaims { get; set; }
}

/// <summary>Query parameters for the check-role endpoint (reserved for future use).</summary>
public sealed record CheckRoleRequest(string? Phone, string? UserId);
