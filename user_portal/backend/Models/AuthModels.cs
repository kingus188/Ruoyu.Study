namespace WebApi.Models;

public class SmsLoginRequest
{
    public string Phone { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public class LoginResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? AccessToken { get; set; }
    public string? RefreshToken { get; set; }
    public long ExpiresIn { get; set; }
    public long ExpiresAt { get; set; }
    public UserInfo? UserInfo { get; set; }
    public List<StudentInfo>? Students { get; set; }
    public bool HasStudent { get; set; } = true;
}

public class UserInfo
{
    public string UserId { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string AuthMethod { get; set; } = string.Empty;
}

public class StudentInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Grade { get; set; }
}

public class MistakeUploadResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string MistakeId { get; set; } = string.Empty;
    public int ImageCount { get; set; }
}

public class MistakeDeleteResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class MistakeListResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int Size { get; set; }
    public List<MistakeItem> Items { get; set; } = new();
}

public class MistakeItem
{
    public string Id { get; set; } = string.Empty;
    public int Status { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
    public int Subject { get; set; }
    public int Grade { get; set; }
}
