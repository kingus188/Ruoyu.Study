using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ruoyu.Study.MistakeBff.HttpClients;

// ===== DTOs matching student service HTTP response payload (the "data" portion) =====

public class StageImageResult
{
    public bool Success { get; set; }
    public string StagingPath { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
}

public class HomeworkImagesResult
{
    public bool Success { get; set; }
    public List<string> ImagePaths { get; set; } = new();
    public string ErrorMessage { get; set; } = string.Empty;
}

public class HomeworkImageContentResult
{
    public bool Success { get; set; }
    public byte[] Data { get; set; } = Array.Empty<byte>();
    public string ContentType { get; set; } = "image/jpeg";
}

public class ImageEntryDto
{
    public string Path { get; set; } = string.Empty;
    public string Type { get; set; } = "mistake";
}

public class UploadRecordDto
{
    public string Id { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public int Status { get; set; }
    public List<ImageEntryDto> ImageEntries { get; set; } = new();
    public List<int> ImageRotations { get; set; } = new();
    public string Comments { get; set; } = string.Empty;
    public string ReturnReason { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string UpdatedAt { get; set; } = string.Empty;
}

public class DuplicateImageInfoDto
{
    public int ImageIndex { get; set; }
    public string UploadRecordId { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
}

public class UploadImagesResult
{
    public bool Success { get; set; }
    public UploadRecordDto? Record { get; set; }
    public List<DuplicateImageInfoDto> Duplicates { get; set; } = new();
}

public class ImageExistenceInfoDto
{
    public int ImageIndex { get; set; }
    public bool Exists { get; set; }
    public string UploadRecordId { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
}

public class CheckImagesExistResult
{
    public List<ImageExistenceInfoDto> Items { get; set; } = new();
}

public class PresignedUrlResult
{
    public string Url { get; set; } = string.Empty;
    public int ExpirySeconds { get; set; }
}

public class UploadRecordsPage
{
    public List<UploadRecordDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public sealed class ProcessingUploadScanPage
{
    public List<UploadRecordDto>? Items { get; set; }
    public bool HasMore { get; set; }
    public string? NextCursor { get; set; }
}

public enum ProcessingUploadScanFailure
{
    HttpStatus,
    Business,
    Transport,
    Timeout,
    InvalidResponse
}

public sealed class ProcessingUploadScanException : Exception
{
    public ProcessingUploadScanFailure Failure { get; }

    public ProcessingUploadScanException(ProcessingUploadScanFailure failure, string message, Exception? inner = null)
        : base(message, inner) => Failure = failure;
}

public class RemoveImageResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public bool RecordDeleted { get; set; }
    public int RemainingImageCount { get; set; }
}

public class DeleteRecordResult
{
    public bool Success { get; set; }
}

public class AppendImagesResult
{
    public bool Success { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public UploadRecordDto? Record { get; set; }
    public List<DuplicateImageInfoDto> Duplicates { get; set; } = new();
}

public class ResetStatusResult
{
    public bool Success { get; set; }
}

public class StudentInfoDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Grade { get; set; }
    public bool IsDefault { get; set; }
    public List<string> IdentityAccountIds { get; set; } = new();
    public long CreatedAt { get; set; }
    public long UpdatedAt { get; set; }
}

public class StudentsByAccountResult
{
    public List<StudentInfoDto> Students { get; set; } = new();
}

public class SetDefaultResult
{
    public bool Success { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
}

public class OpenSubjectItemDto
{
    public string Id { get; set; } = string.Empty;
    public int Subject { get; set; }
    public string OpenStartDate { get; set; } = string.Empty;
    public string OpenEndDate { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public class OpenSubjectsResult
{
    public List<OpenSubjectItemDto> Subjects { get; set; } = new();
}

// ===== DTOs for mistake→student calls (added per ADR-001-mistake-webapi-only) =====

public class CreateReturnedRecordRequest
{
    public List<ImageEntryDto> ImageEntries { get; set; } = new();
    public string? Comments { get; set; }
    public string? ReturnReason { get; set; }

    /// <summary>
    /// Optional idempotency key (IKJEY4): same key + same payload replays the
    /// stored record; same key + different payload is a payload conflict.
    /// Null keeps the legacy behavior.
    /// </summary>
    public string? OperationId { get; set; }
}

/// <summary>
/// Outcome classification of <see cref="IStudentHttpClient.CreateReturnedRecordAsync"/>
/// (IKJEY4): Succeeded (record created or replayed), PayloadConflict (the
/// operationId was already used with a different payload; no side effects on
/// this attempt) or Unknown (transport failure, timeout or unreadable
/// response — whether Student created the record is unknown and must be
/// read back before retrying with the same operationId).
/// </summary>
public enum CreateReturnedRecordStatus
{
    Succeeded = 0,
    PayloadConflict = 1,
    Unknown = 2
}

public class CreateReturnedRecordOutcome
{
    public CreateReturnedRecordStatus Status { get; set; } = CreateReturnedRecordStatus.Unknown;
    public bool Replayed { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class RemoveProcessedImagesResult
{
    public bool Success { get; set; }
    public bool RecordDeleted { get; set; }
    public int RemainingImageCount { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;

    /// <summary>
    /// Passthrough of the Student failure classification (IKJEY6):
    /// "none", "unknown_record" (record does not exist and no removal
    /// tombstone proves a prior completion — investigate, do not retry) or
    /// empty when Student did not send one.
    /// </summary>
    public string ErrorKind { get; set; } = string.Empty;
}

// ===== Interface =====

public interface IStudentHttpClient
{
    Task<StageImageResult> StageImageAsync(byte[] imageData, string contentType, CancellationToken ct = default);
    Task<HomeworkImagesResult> PromoteHomeworkImagesAsync(string studentId, string homeworkId, List<string> partIds, CancellationToken ct = default);
    Task DeleteHomeworkImagesAsync(string studentId, string homeworkId, List<string> imagePaths, CancellationToken ct = default);
    Task<HomeworkImagesResult> PromoteHomeworkAssignmentImagesAsync(string studentId, string homeworkId, List<string> partIds, CancellationToken ct = default);
    Task DeleteHomeworkAssignmentImagesAsync(string studentId, string homeworkId, List<string> imagePaths, CancellationToken ct = default);
    Task<HomeworkImageContentResult> DownloadHomeworkImageAsync(string objectPath, CancellationToken ct = default);
    Task<UploadImagesResult> UploadImagesByPathsAsync(string studentId, List<string> stagingPaths, List<string>? clientHashes, string? comments, CancellationToken ct = default);
    Task<CheckImagesExistResult> CheckImagesExistAsync(string studentId, List<string> imageHashes, CancellationToken ct = default);
    Task<PresignedUrlResult> GetPresignedUrlAsync(string objectPath, int expirySeconds, string? size, CancellationToken ct = default);
    Task<UploadRecordsPage> GetUploadRecordsAsync(string studentId, int status, int page, int pageSize, CancellationToken ct = default);
    Task<UploadRecordDto> GetUploadRecordAsync(string studentId, string recordId, CancellationToken ct = default);
    Task<UploadRecordDto?> GetUploadRecordStrictAsync(string studentId, string recordId, CancellationToken ct = default);
    Task<RemoveImageResult> RemoveImageFromRecordAsync(string studentId, string recordId, int imageIndex, CancellationToken ct = default);
    Task<DeleteRecordResult> DeleteUploadRecordAsync(string studentId, string recordId, bool deleteOssFiles, CancellationToken ct = default);
    Task<AppendImagesResult> AppendImagesToRecordAsync(string studentId, string recordId, List<string> stagingPaths, List<string>? clientHashes, CancellationToken ct = default);
    Task<ResetStatusResult> ResetUploadRecordStatusAsync(string studentId, string recordId, int targetStatus, CancellationToken ct = default);
    Task MarkUploadRecordAsReturnedAsync(string studentId, string recordId, string? comments, string? returnReason, CancellationToken ct = default);
    Task<StudentsByAccountResult> GetStudentsByIdentityAccountIdAsync(string accountId, CancellationToken ct = default);
    Task<SetDefaultResult> SetDefaultStudentAsync(string studentId, string identityAccountId, CancellationToken ct = default);
    Task<OpenSubjectsResult> GetStudentOpenSubjectsAsync(string studentId, bool activeOnly, CancellationToken ct = default);

    // ===== Mistake service extensions (mistake→student calls per ADR-001-mistake-webapi-only) =====
    Task<CreateReturnedRecordOutcome> CreateReturnedRecordAsync(string studentId, List<ImageEntryDto> imageEntries, string? comments, string? returnReason, string? operationId, CancellationToken ct = default);
    Task<UploadRecordsPage> GetProcessingUploadRecordsAsync(int page, int pageSize, CancellationToken ct = default);
    Task<ProcessingUploadScanPage> ScanProcessingUploadRecordsAsync(string? cursor, int pageSize, CancellationToken ct = default);
    Task<RemoveProcessedImagesResult> RemoveProcessedImagesAsync(string recordId, List<string> imagePaths, CancellationToken ct = default);

    /// <summary>
    /// Strict variant of <see cref="GetStudentsByIdentityAccountIdAsync"/> for
    /// authorization ownership resolution (Mistake IKJEPZ): unlike the
    /// legacy method it never swallows failures into an ambiguous empty
    /// result. Any transport failure, non-success envelope or timeout throws,
    /// so the caller can fail closed instead of misreading "call failed" as
    /// "account has no students".
    /// </summary>
    Task<StudentsByAccountResult> GetStudentsByIdentityAccountIdStrictAsync(string accountId, CancellationToken ct = default);
}

// ===== Implementation =====

public class StudentHttpClient : IStudentHttpClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<StudentHttpClient> _logger;
    private readonly IHttpClientFactory? _clientFactory;
    internal const string StrictUploadRecordClientName = "StudentUploadRecordLookup";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public StudentHttpClient(HttpClient httpClient, ILogger<StudentHttpClient> logger, IHttpClientFactory? clientFactory = null)
    {
        _httpClient = httpClient;
        _logger = logger;
        _clientFactory = clientFactory;
    }

    public async Task<StageImageResult> StageImageAsync(byte[] imageData, string contentType, CancellationToken ct = default)
    {
        try
        {
            using var form = new MultipartFormDataContent();
            var fileContent = new ByteArrayContent(imageData);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrWhiteSpace(contentType) ? "image/jpeg" : contentType);
            form.Add(fileContent, "file", "upload.jpg");

            using var response = await _httpClient.PostAsync("/api/oss/stage-image", form, ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<StageImageResult>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "StageImage failed";
                _logger.LogWarning("StageImage failed: {Message}, Status: {Status}", msg, response.StatusCode);
                return new StageImageResult { Success = false, ErrorMessage = msg };
            }

            return envelope.Data ?? new StageImageResult { Success = false, ErrorMessage = "Empty response data" };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "StageImage HTTP request failed");
            return new StageImageResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    public async Task<HomeworkImagesResult> PromoteHomeworkImagesAsync(
        string studentId, string homeworkId, List<string> partIds, CancellationToken ct = default)
    {
        try
        {
            var body = new { studentId, homeworkId, partIds };
            using var response = await _httpClient.PostAsJsonAsync("/api/oss/homework-images/promote", body, JsonOptions, ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<HomeworkImagesResult>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var message = envelope?.Message ?? "PromoteHomeworkImages failed";
                _logger.LogWarning("PromoteHomeworkImages failed: {Message}, Status: {Status}", message, response.StatusCode);
                return new HomeworkImagesResult { Success = false, ErrorMessage = message };
            }
            return envelope.Data ?? new HomeworkImagesResult { Success = false, ErrorMessage = "Empty response data" };
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            _logger.LogError(ex, "PromoteHomeworkImages request failed");
            return new HomeworkImagesResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    public async Task DeleteHomeworkImagesAsync(
        string studentId, string homeworkId, List<string> imagePaths, CancellationToken ct = default)
    {
        try
        {
            var body = new { studentId, homeworkId, imagePaths };
            using var response = await _httpClient.PostAsJsonAsync("/api/oss/homework-images/delete", body, JsonOptions, ct);
            if (!response.IsSuccessStatusCode)
                _logger.LogWarning("DeleteHomeworkImages compensation failed with status {Status}", response.StatusCode);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "DeleteHomeworkImages compensation request failed");
        }
    }

    public async Task<HomeworkImagesResult> PromoteHomeworkAssignmentImagesAsync(
        string studentId, string homeworkId, List<string> partIds, CancellationToken ct = default)
    {
        using var response = await _httpClient.PostAsJsonAsync("/api/oss/homework-assignment-images/promote",
            new { studentId, homeworkId, partIds }, JsonOptions, ct);
        var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<HomeworkImagesResult>>(JsonOptions, ct);
        return response.IsSuccessStatusCode && envelope?.Success == true && envelope.Data != null
            ? envelope.Data : new HomeworkImagesResult { Success = false, ErrorMessage = "Assignment image promotion failed" };
    }

    public async Task DeleteHomeworkAssignmentImagesAsync(
        string studentId, string homeworkId, List<string> imagePaths, CancellationToken ct = default)
    {
        using var response = await _httpClient.PostAsJsonAsync("/api/oss/homework-assignment-images/delete",
            new { studentId, homeworkId, imagePaths }, JsonOptions, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task<HomeworkImageContentResult> DownloadHomeworkImageAsync(
        string objectPath, CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.GetAsync(
                $"/api/oss/homework-image-content?objectPath={Uri.EscapeDataString(objectPath)}", ct);
            if (!response.IsSuccessStatusCode) return new HomeworkImageContentResult();
            return new HomeworkImageContentResult
            {
                Success = true,
                Data = await response.Content.ReadAsByteArrayAsync(ct),
                ContentType = response.Content.Headers.ContentType?.MediaType ?? "image/jpeg"
            };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Homework image download failed");
            return new HomeworkImageContentResult();
        }
    }

    public async Task<UploadImagesResult> UploadImagesByPathsAsync(string studentId, List<string> stagingPaths, List<string>? clientHashes, string? comments, CancellationToken ct = default)
    {
        try
        {
            var body = new { stagingPaths, clientHashes, comments };
            using var response = await _httpClient.PostAsJsonAsync($"/api/students/{studentId}/uploads/by-paths", body, JsonOptions, ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<UploadImagesResult>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "UploadImagesByPaths failed";
                _logger.LogWarning("UploadImagesByPaths failed: {Message}, Status: {Status}", msg, response.StatusCode);
                return new UploadImagesResult { Success = false };
            }

            return envelope.Data ?? new UploadImagesResult { Success = false };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "UploadImagesByPaths HTTP request failed");
            return new UploadImagesResult { Success = false };
        }
    }

    public async Task<CheckImagesExistResult> CheckImagesExistAsync(string studentId, List<string> imageHashes, CancellationToken ct = default)
    {
        try
        {
            var body = new { imageHashes };
            using var response = await _httpClient.PostAsJsonAsync($"/api/students/{studentId}/uploads/check-images", body, JsonOptions, ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<CheckImagesExistResult>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "CheckImagesExist failed";
                _logger.LogWarning("CheckImagesExist failed: {Message}, Status: {Status}", msg, response.StatusCode);
                return new CheckImagesExistResult();
            }

            return envelope.Data ?? new CheckImagesExistResult();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "CheckImagesExist HTTP request failed");
            return new CheckImagesExistResult();
        }
    }

    public async Task<PresignedUrlResult> GetPresignedUrlAsync(string objectPath, int expirySeconds, string? size, CancellationToken ct = default)
    {
        try
        {
            var body = new { objectPath, expirySeconds, size };
            using var response = await _httpClient.PostAsJsonAsync("/api/oss/presigned-url", body, JsonOptions, ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<PresignedUrlResult>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "GetPresignedUrl failed";
                _logger.LogWarning("GetPresignedUrl failed: {Message}, Status: {Status}", msg, response.StatusCode);
                return new PresignedUrlResult();
            }

            return envelope.Data ?? new PresignedUrlResult();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "GetPresignedUrl HTTP request failed");
            return new PresignedUrlResult();
        }
    }

    public async Task<UploadRecordsPage> GetUploadRecordsAsync(string studentId, int status, int page, int pageSize, CancellationToken ct = default)
    {
        try
        {
            var url = $"/api/students/{studentId}/uploads?status={status}&page={page}&pageSize={pageSize}";
            using var response = await _httpClient.GetAsync(url, ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<UploadRecordsPage>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "GetUploadRecords failed";
                _logger.LogWarning("GetUploadRecords failed: {Message}, Status: {Status}", msg, response.StatusCode);
                return new UploadRecordsPage();
            }

            return envelope.Data ?? new UploadRecordsPage();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "GetUploadRecords HTTP request failed");
            return new UploadRecordsPage();
        }
    }

    public async Task<UploadRecordDto> GetUploadRecordAsync(string studentId, string recordId, CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.GetAsync($"/api/students/{studentId}/uploads/{recordId}", ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<UploadRecordDto>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "GetUploadRecord failed";
                _logger.LogWarning("GetUploadRecord failed: {Message}, Status: {Status}", msg, response.StatusCode);
                return new UploadRecordDto();
            }

            return envelope.Data ?? new UploadRecordDto();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "GetUploadRecord HTTP request failed");
            return new UploadRecordDto();
        }
    }

    /// <summary>Only a scoped HTTP 404 proves that the requested record is absent.</summary>
    public async Task<UploadRecordDto?> GetUploadRecordStrictAsync(string studentId, string recordId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            var path = $"/api/students/{Uri.EscapeDataString(studentId)}/uploads/{Uri.EscapeDataString(recordId)}";
            using var strictClient = _clientFactory?.CreateClient(StrictUploadRecordClientName);
            using var response = await (strictClient ?? _httpClient).GetAsync(path, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                return null;
            if (response.StatusCode != System.Net.HttpStatusCode.OK)
                throw new UploadRecordLookupException();

            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<UploadRecordDto>>(JsonOptions, ct)
                .ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            var record = envelope?.Data;
            if (envelope?.Success != true || record is null ||
                !Guid.TryParse(recordId, out var requestedId) ||
                !Guid.TryParse(record.Id, out var returnedId) || requestedId != returnedId ||
                record.Status is < 1 or > 5)
                throw new UploadRecordLookupException();

            return record;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw new OperationCanceledException(ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException or IOException or InvalidOperationException)
        {
            // Remote responses and transport exceptions can contain private data.
            throw new UploadRecordLookupException();
        }
    }

    public async Task<RemoveImageResult> RemoveImageFromRecordAsync(string studentId, string recordId, int imageIndex, CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.DeleteAsync($"/api/students/{studentId}/uploads/{recordId}/images/{imageIndex}", ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<RemoveImageResult>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "RemoveImageFromRecord failed";
                _logger.LogWarning("RemoveImageFromRecord failed: {Message}, Status: {Status}", msg, response.StatusCode);
                return new RemoveImageResult { Success = false, Message = msg };
            }

            return envelope.Data ?? new RemoveImageResult { Success = false };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "RemoveImageFromRecord HTTP request failed");
            return new RemoveImageResult { Success = false, Message = ex.Message };
        }
    }

    public async Task<DeleteRecordResult> DeleteUploadRecordAsync(string studentId, string recordId, bool deleteOssFiles, CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.DeleteAsync($"/api/students/{studentId}/uploads/{recordId}?deleteOssFiles={deleteOssFiles.ToString().ToLowerInvariant()}", ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<object>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "DeleteUploadRecord failed";
                _logger.LogWarning("DeleteUploadRecord failed: {Message}, Status: {Status}", msg, response.StatusCode);
                return new DeleteRecordResult { Success = false };
            }

            return new DeleteRecordResult { Success = true };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "DeleteUploadRecord HTTP request failed");
            return new DeleteRecordResult { Success = false };
        }
    }

    public async Task<AppendImagesResult> AppendImagesToRecordAsync(string studentId, string recordId, List<string> stagingPaths, List<string>? clientHashes, CancellationToken ct = default)
    {
        try
        {
            var body = new { stagingPaths, clientHashes };
            using var response = await _httpClient.PostAsJsonAsync($"/api/students/{studentId}/uploads/{recordId}/append", body, JsonOptions, ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<AppendImagesResult>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "AppendImagesToRecord failed";
                _logger.LogWarning("AppendImagesToRecord failed: {Message}, Status: {Status}", msg, response.StatusCode);
                return new AppendImagesResult { Success = false, ErrorMessage = msg };
            }

            return envelope.Data ?? new AppendImagesResult { Success = false };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "AppendImagesToRecord HTTP request failed");
            return new AppendImagesResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    public async Task<ResetStatusResult> ResetUploadRecordStatusAsync(string studentId, string recordId, int targetStatus, CancellationToken ct = default)
    {
        try
        {
            var body = new { targetStatus };
            using var response = await _httpClient.PostAsJsonAsync($"/api/students/{studentId}/uploads/{recordId}/reset-status", body, JsonOptions, ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<object>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "ResetUploadRecordStatus failed";
                _logger.LogWarning("ResetUploadRecordStatus failed: {Message}, Status: {Status}", msg, response.StatusCode);
                return new ResetStatusResult { Success = false };
            }

            return new ResetStatusResult { Success = true };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "ResetUploadRecordStatus HTTP request failed");
            return new ResetStatusResult { Success = false };
        }
    }

    public async Task MarkUploadRecordAsReturnedAsync(string studentId, string recordId, string? comments, string? returnReason, CancellationToken ct = default)
    {
        try
        {
            var body = new { comments, returnReason };
            using var response = await _httpClient.PostAsJsonAsync($"/api/students/{studentId}/uploads/{recordId}/mark-returned", body, JsonOptions, ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<object>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "MarkUploadRecordAsReturned failed";
                _logger.LogWarning("MarkUploadRecordAsReturned failed: {Message}, Status: {Status}", msg, response.StatusCode);
            }
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "MarkUploadRecordAsReturned HTTP request failed");
        }
    }

    public async Task<StudentsByAccountResult> GetStudentsByIdentityAccountIdAsync(string accountId, CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.GetAsync($"/api/accounts/{accountId}/students", ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<StudentsByAccountResult>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "GetStudentsByIdentityAccountId failed";
                _logger.LogWarning("GetStudentsByIdentityAccountId failed: {Message}, Status: {Status}", msg, response.StatusCode);
                return new StudentsByAccountResult();
            }

            return envelope.Data ?? new StudentsByAccountResult();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "GetStudentsByIdentityAccountId HTTP request failed");
            return new StudentsByAccountResult();
        }
    }

    public async Task<StudentsByAccountResult> GetStudentsByIdentityAccountIdStrictAsync(string accountId, CancellationToken ct = default)
    {
        // Authorization ownership resolution must distinguish "call failed"
        // from "account maps to no student", so failures throw instead of
        // degrading to an empty list. Timeouts (TaskCanceledException) and
        // payload errors propagate unchanged.
        using var response = await _httpClient.GetAsync($"/api/accounts/{accountId}/students", ct);
        var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<StudentsByAccountResult>>(JsonOptions, ct);
        if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
        {
            var msg = envelope?.Message ?? "GetStudentsByIdentityAccountIdStrict failed";
            _logger.LogWarning("GetStudentsByIdentityAccountIdStrict failed: {Message}, Status: {Status}", msg, response.StatusCode);
            throw new HttpRequestException(msg, null, response.StatusCode);
        }

        return envelope.Data ?? new StudentsByAccountResult();
    }

    public async Task<SetDefaultResult> SetDefaultStudentAsync(string studentId, string identityAccountId, CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.PutAsync($"/api/students/{studentId}/default-account/{identityAccountId}", content: null, ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<object>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "SetDefaultStudent failed";
                _logger.LogWarning("SetDefaultStudent failed: {Message}, Status: {Status}", msg, response.StatusCode);
                return new SetDefaultResult { Success = false, ErrorMessage = msg };
            }

            return new SetDefaultResult { Success = true };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "SetDefaultStudent HTTP request failed");
            return new SetDefaultResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    public async Task<OpenSubjectsResult> GetStudentOpenSubjectsAsync(string studentId, bool activeOnly, CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.GetAsync($"/api/students/{studentId}/subjects?activeOnly={activeOnly.ToString().ToLowerInvariant()}", ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<OpenSubjectsResult>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "GetStudentOpenSubjects failed";
                _logger.LogWarning("GetStudentOpenSubjects failed: {Message}, Status: {Status}", msg, response.StatusCode);
                return new OpenSubjectsResult();
            }

            return envelope.Data ?? new OpenSubjectsResult();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "GetStudentOpenSubjects HTTP request failed");
            return new OpenSubjectsResult();
        }
    }

    public async Task<CreateReturnedRecordOutcome> CreateReturnedRecordAsync(string studentId, List<ImageEntryDto> imageEntries, string? comments, string? returnReason, string? operationId, CancellationToken ct = default)
    {
        var body = new CreateReturnedRecordRequest
        {
            ImageEntries = imageEntries,
            Comments = comments,
            ReturnReason = returnReason,
            OperationId = operationId
        };
        try
        {
            using var response = await _httpClient.PostAsJsonAsync($"/api/students/{studentId}/uploads/returned", body, JsonOptions, ct);
            if ((int)response.StatusCode == 409)
            {
                var conflictEnvelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<object>>(JsonOptions, ct);
                var conflictMessage = conflictEnvelope?.Message ?? "CreateReturnedRecord payload conflict";
                _logger.LogWarning("CreateReturnedRecord payload conflict: {Message}, Status: {Status}", conflictMessage, response.StatusCode);
                return new CreateReturnedRecordOutcome
                {
                    Status = CreateReturnedRecordStatus.PayloadConflict,
                    Message = conflictMessage
                };
            }

            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<CreateReturnedRecordOutcomeData>>(JsonOptions, ct);
            if (response.IsSuccessStatusCode && envelope is not null && envelope.Success
                && envelope.Data is not null && envelope.Data.Success)
            {
                return new CreateReturnedRecordOutcome
                {
                    Status = CreateReturnedRecordStatus.Succeeded,
                    Replayed = envelope.Data.Replayed,
                    Message = envelope.Message ?? string.Empty
                };
            }

            // Non-success response with a known status (e.g. 400 validation)
            // or a business-level failure: the record was not confirmed
            // created, so the result stays unknown to the caller.
            var msg = envelope?.Message ?? "CreateReturnedRecord failed";
            _logger.LogWarning("CreateReturnedRecord failed: {Message}, Status: {Status}", msg, response.StatusCode);
            return new CreateReturnedRecordOutcome
            {
                Status = CreateReturnedRecordStatus.Unknown,
                Message = msg
            };
        }
        catch (HttpRequestException ex)
        {
            // Not swallowed: the transport failure is surfaced as an explicit
            // Unknown outcome whose message carries the original exception.
            _logger.LogError(ex, "CreateReturnedRecord HTTP request failed; whether the record was created is unknown");
            return new CreateReturnedRecordOutcome
            {
                Status = CreateReturnedRecordStatus.Unknown,
                Message = ex.Message
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogError(ex, "CreateReturnedRecord HTTP request timed out; whether the record was created is unknown");
            return new CreateReturnedRecordOutcome
            {
                Status = CreateReturnedRecordStatus.Unknown,
                Message = "CreateReturnedRecord timed out"
            };
        }
    }

    public async Task<UploadRecordsPage> GetProcessingUploadRecordsAsync(int page, int pageSize, CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.GetAsync($"/api/uploads/processing?page={page}&pageSize={pageSize}", ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<UploadRecordsPage>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "GetProcessingUploadRecords failed";
                _logger.LogWarning("GetProcessingUploadRecords failed: {Message}, Status: {Status}", msg, response.StatusCode);
                return new UploadRecordsPage();
            }

            return envelope.Data ?? new UploadRecordsPage();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "GetProcessingUploadRecords HTTP request failed");
            return new UploadRecordsPage();
        }
    }

    public async Task<ProcessingUploadScanPage> ScanProcessingUploadRecordsAsync(string? cursor, int pageSize, CancellationToken ct = default)
    {
        var url = $"/api/uploads/processing/scan?pageSize={pageSize}";
        if (cursor is not null)
            url += "&cursor=" + Uri.EscapeDataString(cursor);

        try
        {
            using var response = await _httpClient.GetAsync(url, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                throw new ProcessingUploadScanException(ProcessingUploadScanFailure.HttpStatus,
                    $"Student scan returned HTTP {(int)response.StatusCode}.");

            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<ProcessingUploadScanPage>>(JsonOptions, ct)
                .ConfigureAwait(false);
            if (envelope is null)
                throw new ProcessingUploadScanException(ProcessingUploadScanFailure.InvalidResponse, "Student scan response is empty.");
            if (!envelope.Success)
                throw new ProcessingUploadScanException(ProcessingUploadScanFailure.Business, "Student scan reported failure.");

            var page = envelope.Data;
            if (page?.Items is null || page.HasMore != !string.IsNullOrWhiteSpace(page.NextCursor) ||
                page.Items.Count > pageSize || (page.HasMore && page.Items.Count == 0) ||
                page.Items.Any(item => item is null ||
                    !Guid.TryParse(item.Id, out _) || string.IsNullOrWhiteSpace(item.StudentId) ||
                    item.ImageEntries is null || item.ImageEntries.Any(entry => entry is null || string.IsNullOrWhiteSpace(entry.Path))))
                throw new ProcessingUploadScanException(ProcessingUploadScanFailure.InvalidResponse,
                    "Student scan response is incomplete.");

            return page;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException ex)
        {
            throw new ProcessingUploadScanException(ProcessingUploadScanFailure.Timeout, "Student scan timed out.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ProcessingUploadScanException(ProcessingUploadScanFailure.Transport, "Student scan transport failed.", ex);
        }
        catch (System.Text.Json.JsonException ex)
        {
            throw new ProcessingUploadScanException(ProcessingUploadScanFailure.InvalidResponse, "Student scan JSON is invalid.", ex);
        }
    }

    public async Task<RemoveProcessedImagesResult> RemoveProcessedImagesAsync(string recordId, List<string> imagePaths, CancellationToken ct = default)
    {
        try
        {
            var body = new { imagePaths };
            using var response = await _httpClient.PostAsJsonAsync($"/api/uploads/{recordId}/remove-processed", body, JsonOptions, ct);
            var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<RemoveProcessedImagesResult>>(JsonOptions, ct);
            if (!response.IsSuccessStatusCode || envelope is null || !envelope.Success)
            {
                var msg = envelope?.Message ?? "RemoveProcessedImages failed";
                _logger.LogWarning("RemoveProcessedImages failed: {Message}, Status: {Status}", msg, response.StatusCode);
                return new RemoveProcessedImagesResult { Success = false, ErrorMessage = msg };
            }

            return envelope.Data ?? new RemoveProcessedImagesResult { Success = false };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "RemoveProcessedImages HTTP request failed");
            return new RemoveProcessedImagesResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    // ===== Envelope for deserializing { success, data, message } responses =====

    private class ApiEnvelope<T>
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("data")]
        public T? Data { get; set; }

        [JsonPropertyName("message")]
        public string? Message { get; set; }
    }

    // Payload of the returned-record creation response: { success, replayed, record }.
    private class CreateReturnedRecordOutcomeData
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("replayed")]
        public bool Replayed { get; set; }
    }
}

// ===== DI extension =====

public static class StudentHttpClientServiceCollectionExtensions
{
    public static IServiceCollection AddStudentHttpClient(this IServiceCollection services, string baseAddress)
    {
        services.AddHttpClient(StudentHttpClient.StrictUploadRecordClientName, client =>
        {
            client.BaseAddress = new Uri(baseAddress);
        }).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

        services.AddHttpClient<IStudentHttpClient, StudentHttpClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(baseAddress);
        });
        return services;
    }
}
