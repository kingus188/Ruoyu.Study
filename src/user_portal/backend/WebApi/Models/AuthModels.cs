using Ruoyu.Study.Common.Constants;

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
    public bool HasStudent { get; set; } = true;
}

public class UserInfo
{
    public string UserId { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string AuthMethod { get; set; } = string.Empty;
}

// Identity HTTP 集成 DTO（用于 POST /api/auth/token 请求/响应反序列化，仅 AuthController 内部使用）
public class IdentityTokenRequest
{
    public string GrantType { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Code { get; set; }
}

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
}

public class IdentitySmsCodeResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class StudentInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}

public class DuplicateImageInfoItem
{
    public int ImageIndex { get; set; }
    public string UploadRecordId { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
}

public class ImageUploadResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string UploadRecordId { get; set; } = string.Empty;
    public int ImageCount { get; set; }
    public List<DuplicateImageInfoItem> Duplicates { get; set; } = new();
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

public class ImageUploadCommitRequest
{
    public string StudentId { get; set; } = string.Empty;
    public List<string> PartIds { get; set; } = new();
}

public class CheckImagesRequest
{
    public string StudentId { get; set; } = string.Empty;
    public List<string> ImageHashes { get; set; } = new();
}

public class AppendImagesRequest
{
    public string StudentId { get; set; } = string.Empty;
    public List<string> PartIds { get; set; } = new();
}

public class AppendImagesResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int ImageCount { get; set; }
    public List<DuplicateImageInfoItem> Duplicates { get; set; } = new();
}

public class CheckImagesResponse
{
    public List<ImageExistenceResultItem> Results { get; set; } = new();
}

public class ImageExistenceResultItem
{
    public int ImageIndex { get; set; }
    public bool Exists { get; set; }
    public string UploadRecordId { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
}

public class SetDefaultStudentRequest
{
    public string StudentId { get; set; } = string.Empty;
}

public class UploadRecordListResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int Total { get; set; }
    public int TotalPages { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<UploadRecordItem> Data { get; set; } = new();
}

public class UploadRecordItem
{
    public string Id { get; set; } = string.Empty;
    public string Status { get; set; } = "processing";
    public string CreatedAt { get; set; } = string.Empty;
    public string? ThumbnailUrl { get; set; }
    public string? ImageUrl { get; set; }
    public int ImageCount { get; set; }
    public string? Description { get; set; }
    public string? FailReason { get; set; }
    public string? Comments { get; set; }
    public string? ReturnReason { get; set; }
    public string RecordType { get; set; } = "upload";
    public List<string> ThumbnailUrls { get; set; } = new();
    public List<string> ImageUrls { get; set; } = new();
}

public class UploadRecordDetailResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public UploadRecordItem? Data { get; set; }
}

public class UploadRecordDeleteResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class UploadRecordResubmitResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class TaskRecordItem
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string TaskType { get; set; } = "homework";
    public string Status { get; set; } = "pending";
    public string? PdfUrl { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
    public string? CompletedAt { get; set; }
    public string? Subject { get; set; }
    public string? GradeName { get; set; }
    public string RecordType { get; set; } = "task";
}

public class PendingListResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int Total { get; set; }
    public int TotalPages { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<PendingItem> Data { get; set; } = new();
}

public class PendingItem
{
    public string RecordType { get; set; } = "upload";
    public int SortOrder { get; set; }
    public string Id { get; set; } = string.Empty;
    public string Status { get; set; } = "processing";
    public string CreatedAt { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Subject { get; set; }
    public string? GradeName { get; set; }
    public string? ThumbnailUrl { get; set; }
    public string? ImageUrl { get; set; }
    public int ImageCount { get; set; }
    public List<string> ThumbnailUrls { get; set; } = new();
    public List<string> ImageUrls { get; set; } = new();
    public string? FailReason { get; set; }
    public string? Comments { get; set; }
    public string? ReturnReason { get; set; }
    public string? Title { get; set; }
    public string? TaskType { get; set; }
    public string? PdfUrl { get; set; }
    public string? CompletedAt { get; set; }
}

public static class Mappings
{
    private static readonly Dictionary<int, string> PortalUploadStatusMap = new()
    {
        [1] = "processing",
        [2] = "processing",
        [3] = "completed",
        [4] = "failed",
        [5] = "returned",
    };

    public static string SubjectToName(int subject) =>
        SubjectConstants.DisplayNames.TryGetValue(subject, out var name) ? name : "其他";

    public static int NameToSubject(string? name) =>
        SubjectConstants.FromDisplayName(name);

    public static string GradeToName(int grade) =>
        GradeConstants.DisplayNames.TryGetValue(grade, out var name) ? name : "其他";

    public static int NameToGrade(string? name) =>
        GradeConstants.FromDisplayName(name);

    public static string ReviewStatusToName(int status) =>
        ReviewStatusConstants.GetDisplayName(status);

    public static string UploadStatusToString(int status) =>
        PortalUploadStatusMap.GetValueOrDefault(status, "processing");

    public static string UploadStatusToLabel(int status) =>
        UploadStatusConstants.GetDisplayName(status);
}
