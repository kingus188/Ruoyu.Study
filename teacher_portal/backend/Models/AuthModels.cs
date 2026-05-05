using System.Text.Json.Serialization;

namespace TeacherWebApi.Models;

public class SmsLoginRequest
{
    public string Phone { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public class SmsSendCodeRequest
{
    public string Phone { get; set; } = string.Empty;
}

public class TeacherLoginResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? AccessToken { get; set; }
    public string? RefreshToken { get; set; }
    public long ExpiresIn { get; set; }
    public long ExpiresAt { get; set; }
    public TeacherUserInfo? UserInfo { get; set; }
    public bool IsTeacher { get; set; }
}

public class TeacherUserInfo
{
    public string UserId { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string AuthMethod { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = [];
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

public class AddTeacherRequest
{
    public string Phone { get; set; } = string.Empty;
    public string? Username { get; set; }
}

public class AddTeacherByUserIdRequest
{
    public string UserId { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Username { get; set; }
}

public record IdentityUserItem(
    string UserId,
    string Username,
    string Phone,
    string DisplayName,
    bool IsActive,
    bool IsTeacher);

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
