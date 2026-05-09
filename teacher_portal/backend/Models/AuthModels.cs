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

public class TeacherUserInfo
{
    public string UserId { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string AuthMethod { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = [];
    public int Subject { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public bool SubjectConfigured { get; set; }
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
    public int Subject { get; set; }
}

public class AddTeacherByUserIdRequest
{
    public string UserId { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Username { get; set; }
    public int Subject { get; set; }
}

public class GrantTeacherRequest
{
    public int Subject { get; set; }
}

public class SetSubjectRequest
{
    public int Subject { get; set; }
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

public class MistakeListResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int Total { get; set; }
    public int TotalPages { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<MistakeItem> Data { get; set; } = new();
}

public class MistakeItem
{
    public string Id { get; set; } = string.Empty;
    public int Status { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
    public int Subject { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public int Type { get; set; }
    public string ErrorTypeName { get; set; } = string.Empty;
    public string? ThumbnailUrl { get; set; }
    public string? ImageUrl { get; set; }
    public int ImageCount { get; set; }
    public string? Description { get; set; }
    public List<string> ThumbnailUrls { get; set; } = new();
}

public class MistakeDetailResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public MistakeDetailItem? Data { get; set; }
}

public class MistakeDetailItem
{
    public string Id { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public int Status { get; set; }
    public int Subject { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public int Type { get; set; }
    public string ErrorTypeName { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public List<string> OriginalImages { get; set; } = new();
    public List<string> ThumbnailUrls { get; set; } = new();
    public List<string> ImageUrls { get; set; } = new();
    public string? Comments { get; set; }
    public string? ReturnComment { get; set; }
    public bool IsReturned { get; set; }
}

public static class Mappings
{
    private static readonly Dictionary<int, string> GradeMap = new()
    {
        [1] = "一年级", [2] = "二年级", [3] = "三年级",
        [4] = "四年级", [5] = "五年级", [6] = "六年级",
        [7] = "初一", [8] = "初二", [9] = "初三",
        [10] = "高一", [11] = "高二", [12] = "高三",
    };

    private static readonly Dictionary<int, string> SubjectMap = new()
    {
        [1] = "语文", [2] = "数学", [3] = "英语",
        [4] = "物理", [5] = "化学", [6] = "生物",
        [7] = "历史", [8] = "地理", [9] = "政治",
    };

    private static readonly Dictionary<int, string> ErrorTypeMap = new()
    {
        [1] = "概念理解", [2] = "计算错误", [3] = "审题不清",
        [4] = "思路错误", [5] = "步骤遗漏", [6] = "其他",
    };

    public static string GradeToName(int grade) =>
        GradeMap.GetValueOrDefault(grade, "其他");

    public static string SubjectToName(int subject) =>
        SubjectMap.GetValueOrDefault(subject, "其他");

    public static string ErrorTypeToName(int type) =>
        ErrorTypeMap.GetValueOrDefault(type, "其他");

    public static int NameToSubject(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return 0;
        var match = SubjectMap.FirstOrDefault(kv => 
            string.Equals(kv.Value, name.Trim(), StringComparison.OrdinalIgnoreCase));
        return match.Key;
    }

    public static int NameToGrade(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return 0;
        var match = GradeMap.FirstOrDefault(kv => 
            string.Equals(kv.Value, name.Trim(), StringComparison.OrdinalIgnoreCase));
        return match.Key;
    }
}
