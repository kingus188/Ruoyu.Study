using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace WebApi.Models;

public class SmsLoginRequest
{
    public string Phone { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public class SmsSendCodeRequest
{
    public string Phone { get; set; } = string.Empty;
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
    public bool StudentLookupConfirmed { get; set; }
    public bool HasStudent { get; set; } = true;
}

public class UserInfo
{
    public string UserId { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string AuthMethod { get; set; } = string.Empty;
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
    public int Total { get; set; }
    public int TotalPages { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<MistakeItem> Data { get; set; } = new();
}

public class MistakeItem
{
    public string? QuestionText { get; set; }
    public string? StudentAnswer { get; set; }
    public string? Evidence { get; set; }
    public string? ReferenceAnswer { get; set; }
    public bool AutomaticCollection { get; set; }
    public string Id { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public int Subject { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public string? ThumbnailUrl { get; set; }
    public string? ImageUrl { get; set; }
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
    public IReadOnlyList<string> KnowledgePoints { get; set; } = [];
    public Ruoyu.Study.MistakeBff.HttpClients.ConversationReview? ConversationReview { get; set; }
    public string? WorksheetOutcome { get; set; }
    public string? Explanation { get; set; }
    public string? QuestionText { get; set; }
    public string? StudentAnswer { get; set; }
    public string? Evidence { get; set; }
    public string? ReferenceAnswer { get; set; }
    public bool AutomaticCollection { get; set; }
    public string Id { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public int Subject { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public List<string> ImageUrls { get; set; } = new();
    public List<string> ThumbnailUrls { get; set; } = new();
    public string? Description { get; set; }
}

public class SetDefaultStudentRequest
{
    public string StudentId { get; set; } = string.Empty;
}
