using Ruoyu.Study.Common.Constants;

namespace Ruoyu.Study.MistakeReviewBff.Shared.Models;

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
    public string SourceUploadId { get; set; } = string.Empty;
    public int ReviewStatus { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
    public int Subject { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public string? ThumbnailUrl { get; set; }
    public string? ImageUrl { get; set; }
    public int ImageCount { get; set; }
    public string? Description { get; set; }
    public List<string> ThumbnailUrls { get; set; } = new();
    public List<string> ImageUrls { get; set; } = new();
}

public class PendingReviewUploadItem
{
    public string SourceUploadId { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public int Subject { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public int PendingCount { get; set; }
    public int TotalCount { get; set; }
    public string EarliestCreatedAt { get; set; } = string.Empty;
}

public class PendingReviewItemDto
{
    public string QuestionId { get; set; } = string.Empty;
    public string Id { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public int Subject { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public string SourceUploadId { get; set; } = string.Empty;
    public string? ThumbnailUrl { get; set; }
    public string? ImageUrl { get; set; }
    public int ImageCount { get; set; }
    public string? Description { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
}

public class PendingReviewItemListResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int Total { get; set; }
    public int AllSubjectsTotal { get; set; }
    public Dictionary<int, int> SubjectCounts { get; set; } = new();
    public int TotalPages { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<PendingReviewItemDto> Data { get; set; } = new();
}

public class PendingReviewListResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int Total { get; set; }
    public int TotalPages { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<PendingReviewUploadItem> Data { get; set; } = new();
}

public class ReviewMistakeItemRequest
{
    public string Id { get; set; } = string.Empty;
    public int ReviewStatus { get; set; }
    public string? RootCause { get; set; }
    public int? Grade { get; set; }
    public int? Subject { get; set; }
    public string? ReturnReason { get; set; }
}

public class ReanalyzeMistakeRequest
{
    public string? TeacherDescription { get; set; }
}

public class ReanalyzeMistakeResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public MistakeItem? Data { get; set; }
}

/// <summary>
/// 202 Accepted body for the async reanalyze start endpoint.
/// </summary>
public class StartReanalyzeJobResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public StartReanalyzeJobData? Data { get; set; }
}

public class StartReanalyzeJobData
{
    public string JobId { get; set; } = string.Empty;
}

/// <summary>
/// BFF projection of gRPC ReanalyzeJobDto. Status is the proto enum
/// name string ("Pending" / "Running" / "Completed" / "Failed").
/// </summary>
public class ReanalyzeJobStatusDto
{
    public string JobId { get; set; } = string.Empty;
    public string ItemId { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? NewRootCause { get; set; }
    public string? ErrorMessage { get; set; }
    public string? CreatedAt { get; set; }
    public string? StartedAt { get; set; }
    public string? CompletedAt { get; set; }
    public long? VlDurationMs { get; set; }
}

public class GetReanalyzeJobsResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public List<ReanalyzeJobStatusDto>? Data { get; set; }
}

public class GetActiveReanalyzeJobsResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public List<ReanalyzeJobStatusDto>? Data { get; set; }
}

public class AddMistakeItemApiRequest
{
    public string StudentId { get; set; } = string.Empty;
    public int Subject { get; set; }
    public int Grade { get; set; }
    public string SourceUploadId { get; set; } = string.Empty;
    public List<SourceRegionItem> SourceRegions { get; set; } = new();
    public string? QuestionNumber { get; set; }
    public string? QuestionText { get; set; }
    public string? StudentAnswer { get; set; }
    public string? Comments { get; set; }
}

public class SourceRegionItem
{
    public string SourceImagePath { get; set; } = string.Empty;
    public BoundingBoxItem? BoundingBox { get; set; }
}

public class BoundingBoxItem
{
    public int X1 { get; set; }
    public int Y1 { get; set; }
    public int X2 { get; set; }
    public int Y2 { get; set; }
}

public class MistakeItemReviewDetail
{
    public string Id { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public int Subject { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public string SourceUploadId { get; set; } = string.Empty;
    public List<SourceRegionItem> SourceRegions { get; set; } = new();
    public int ReviewStatus { get; set; }
    public string ReviewStatusName { get; set; } = string.Empty;
    public string? ReviewerId { get; set; }
    public string? ReviewedAt { get; set; }
    public string? RootCause { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
}

public class UploadReviewDetailResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string SourceUploadId { get; set; } = string.Empty;
    public List<MistakeItemReviewDetail> Items { get; set; } = new();
}

public class ReturnMistakeRequest
{
    public string ReturnReason { get; set; } = string.Empty;
}

/// <summary>
/// Subject/Grade/Status mapping helpers shared by all Mistake Review BFF consumers.
/// Backed by ruoyu.common constants, so behavior is consistent across portals.
/// </summary>
public static class Mappings
{
    public static string GradeToName(int grade) =>
        GradeConstants.DisplayNames.TryGetValue(grade, out var name) ? name : "其他";

    public static string SubjectToName(int subject) =>
        SubjectConstants.DisplayNames.TryGetValue(subject, out var name) ? name : "其他";

    public static string SubjectsToNames(List<int> subjects) =>
        string.Join(", ", subjects.Select(SubjectToName));

    public static int NameToSubject(string? name) =>
        SubjectConstants.FromDisplayName(name);

    public static int NameToGrade(string? name) =>
        GradeConstants.FromDisplayName(name);

    public static string ReviewStatusToName(int status) =>
        ReviewStatusConstants.GetDisplayName(status);

    public static string UploadStatusToName(int status) =>
        UploadStatusConstants.GetDisplayName(status);
}
