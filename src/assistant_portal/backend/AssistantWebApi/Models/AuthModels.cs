using System.Text.Json.Serialization;

namespace AssistantWebApi.Models;

public class SmsLoginRequest
{
    public string Phone { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public class SmsSendCodeRequest
{
    public string Phone { get; set; } = string.Empty;
}

public class AssistantLoginResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? AccessToken { get; set; }
    public string? RefreshToken { get; set; }
    public long ExpiresIn { get; set; }
    public long ExpiresAt { get; set; }
    public AssistantUserInfo? UserInfo { get; set; }
    public bool IsAssistant { get; set; }
    public List<StudentInfo>? Students { get; set; }
    public bool HasStudent { get; set; } = true;
}

public class StudentInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}

public class SetDefaultStudentRequest
{
    public string StudentId { get; set; } = string.Empty;
}

public class AssistantUserInfo
{
    public string UserId { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string AuthMethod { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = [];
    public List<int> Subjects { get; set; } = [];
    public string SubjectsName { get; set; } = string.Empty;
    public bool HasSubjects => Subjects.Count > 0;
}

public class CallbackRequest
{
    [JsonPropertyName("user_id")]
    public string UserId { get; set; } = string.Empty;
}

public class CallbackResponse
{
    [JsonPropertyName("roles")]
    public List<string> Roles { get; set; } = [];

    [JsonPropertyName("permissions")]
    public List<string>? Permissions { get; set; }

    [JsonPropertyName("custom_claims")]
    public Dictionary<string, string>? CustomClaims { get; set; }
}

public class AddAssistantRequest
{
    public string Phone { get; set; } = string.Empty;
    public string? Username { get; set; }
    public List<int> Subjects { get; set; } = [];
}

public class AddAssistantByUserIdRequest
{
    public string UserId { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Username { get; set; }
    public List<int> Subjects { get; set; } = [];
}

public class GrantAssistantRequest
{
    public List<int> Subjects { get; set; } = [];
}

public class SetSubjectsRequest
{
    public List<int> Subjects { get; set; } = [];
}

public record IdentityUserItem(
    string UserId,
    string Username,
    string Phone,
    string DisplayName,
    bool IsActive,
    bool IsAssistant);

public record GatewaySearchResponse(
    List<GatewayUserItem>? Items,
    int Total,
    int Page,
    int PageSize);

public record GatewayUserItem(
    string UserId,
    string Username,
    string Phone,
    string DisplayName,
    bool IsActive);

/// <summary>
/// Identity HTTP POST /api/auth/token request body (OAuth2 grant_type mode).
/// AppId/AppSecret are sent via X-Admin-AppId / X-Admin-AppSecret headers.
/// </summary>
public class IdentityTokenRequest
{
    public string GrantType { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Code { get; set; }
    public string? RefreshToken { get; set; }
}

/// <summary>
/// Identity HTTP POST /api/auth/token response body.
/// </summary>
public class IdentityTokenResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public long ExpiresIn { get; set; }
    public long ExpiresAt { get; set; }
    public IdentityUserInfo? UserInfo { get; set; }
}

public class IdentityUserInfo
{
    public string UserId { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string AuthMethod { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = new();
    public List<string> Permissions { get; set; } = new();
}

public class IdentitySmsCodeResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

public sealed record EnumOption(int Value, string Name, string DisplayName);
