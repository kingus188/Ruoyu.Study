using Ruoyu.Study.PortalAuthBff.Shared.Models;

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

public class UpdateAssistantUserIdRequest
{
    public string NewUserId { get; set; } = string.Empty;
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

public sealed record EnumOption(int Value, string Name, string DisplayName);
