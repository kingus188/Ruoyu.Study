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
    public int Status { get; set; }
    public string StatusName { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public int Subject { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public int Type { get; set; }
    public string ErrorTypeName { get; set; } = string.Empty;
    public List<string> ImageUrls { get; set; } = new();
    public List<string> ThumbnailUrls { get; set; } = new();
    public int ImageCount { get; set; }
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
    public string? Title { get; set; }
    public string? TaskType { get; set; }
    public string? PdfUrl { get; set; }
    public string? CompletedAt { get; set; }
}

public static class Mappings
{
    private static readonly Dictionary<int, string> SubjectMap = new()
    {
        [1] = "语文", [2] = "数学", [3] = "英语", [4] = "物理",
        [5] = "化学", [6] = "生物", [7] = "历史", [8] = "地理", [9] = "政治",
    };

    private static readonly Dictionary<string, int> SubjectReverseMap = new()
    {
        ["语文"] = 1, ["数学"] = 2, ["英语"] = 3, ["物理"] = 4,
        ["化学"] = 5, ["生物"] = 6, ["历史"] = 7, ["地理"] = 8, ["政治"] = 9,
    };

    private static readonly Dictionary<int, string> GradeMap = new()
    {
        [1] = "一年级", [2] = "二年级", [3] = "三年级",
        [4] = "四年级", [5] = "五年级", [6] = "六年级",
        [7] = "初一", [8] = "初二", [9] = "初三",
        [10] = "高一", [11] = "高二", [12] = "高三",
    };

    private static readonly Dictionary<string, int> GradeReverseMap = new()
    {
        ["一年级"] = 1, ["二年级"] = 2, ["三年级"] = 3,
        ["四年级"] = 4, ["五年级"] = 5, ["六年级"] = 6,
        ["初一"] = 7, ["初二"] = 8, ["初三"] = 9,
        ["高一"] = 10, ["高二"] = 11, ["高三"] = 12,
    };

    private static readonly Dictionary<int, string> ErrorTypeMap = new()
    {
        [1] = "概念理解", [2] = "计算错误", [3] = "审题不清",
        [4] = "思路错误", [5] = "步骤遗漏", [6] = "其他",
    };

    private static readonly Dictionary<int, string> ReviewStatusMap = new()
    {
        [1] = "待审核", [2] = "已确认", [3] = "已驳回",
    };

    private static readonly Dictionary<int, string> UploadStatusMap = new()
    {
        [1] = "processing",
        [2] = "processing",
        [3] = "completed",
        [4] = "failed",
        [5] = "returned",
    };

    private static readonly Dictionary<int, string> UploadStatusLabelMap = new()
    {
        [1] = "待系统处理",
        [2] = "处理中",
        [3] = "已完成",
        [4] = "处理失败",
        [5] = "已退回",
    };

    public static string SubjectToName(int subject) =>
        SubjectMap.GetValueOrDefault(subject, "其他");

    public static int NameToSubject(string? name) =>
        name is not null && SubjectReverseMap.TryGetValue(name, out var v) ? v : 0;

    public static string GradeToName(int grade) =>
        GradeMap.GetValueOrDefault(grade, "其他");

    public static int NameToGrade(string? name) =>
        name is not null && GradeReverseMap.TryGetValue(name, out var v) ? v : 0;

    public static string ErrorTypeToName(int type) =>
        ErrorTypeMap.GetValueOrDefault(type, "其他");

    public static string ReviewStatusToName(int status) =>
        ReviewStatusMap.GetValueOrDefault(status, "未知");

    public static string UploadStatusToString(int status) =>
        UploadStatusMap.GetValueOrDefault(status, "processing");

    public static string UploadStatusToLabel(int status) =>
        UploadStatusLabelMap.GetValueOrDefault(status, "未知");
}
