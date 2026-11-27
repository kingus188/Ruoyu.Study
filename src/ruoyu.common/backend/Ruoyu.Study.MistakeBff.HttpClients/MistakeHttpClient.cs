using Emenda.HttpContracts;
using MistakeHttpContract = Ruoyu.Study.Mistake.HttpContracts.MistakeHttpContract;
using Ruoyu.Study.Mistake.HttpContracts;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ruoyu.Study.MistakeBff.HttpClients;

// ===== Mistake service DTOs (mirror of Ruoyu.Study.Mistake.Service.Dtos) =====
// These DTOs are duplicated here so the BFF layer does not need a project reference
// to the Mistake.Service project (which would pull in Domain + Database).
// Field names and JSON shapes match the mistake service HTTP endpoints exactly.

public enum MistakeReviewStatus
{
    Unspecified = 0,
    PendingReview = 1,
    Confirmed = 2,
    Rejected = 3,
    // Read filter only: confirmed uploads plus complete automatic conversation items.
    LearnerVisible = 4,
}

public enum MistakeProcessAction
{
    Unspecified = 0,
    Created = 1,
    Analyzed = 2,
    ReviewConfirmed = 3,
    ReviewRejected = 4,
    Practiced = 5,
    Mastered = 6,
    Reanalyzed = 7,
}

public enum MistakeReanalyzeJobStatus
{
    Unspecified = 0,
    Pending = 1,
    Running = 2,
    Completed = 3,
    Failed = 4,
}

public class MistakeBoundingBoxDto
{
    public int X1 { get; set; }
    public int Y1 { get; set; }
    public int X2 { get; set; }
    public int Y2 { get; set; }
}

public class MistakeSourceRegionDto
{
    public string SourceImagePath { get; set; } = string.Empty;
    public MistakeBoundingBoxDto? BoundingBox { get; set; }
}

public class MistakeItemDto
{
    // The conversation snapshot stays for what only it holds: attempts, the evidence hash and the saved analysis.
    // Question text and image roles are read from Content.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ConversationQuestionSnapshot? ConversationSource { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ConversationActive { get; set; }
    public string Id { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public int Subject { get; set; }
    public int Grade { get; set; }
    public string SourceUploadId { get; set; } = string.Empty;
    public List<MistakeSourceRegionDto> SourceRegions { get; set; } = new();
    public MistakeReviewStatus ReviewStatus { get; set; }
    public string ReviewerId { get; set; } = string.Empty;
    public string ReviewedAt { get; set; } = string.Empty;
    public string RootCause { get; set; } = string.Empty;
    public string QuestionId { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string UpdatedAt { get; set; } = string.Empty;

    /// <summary>mistake-http-v7: extraction, conversation or legacy (see <see cref="MistakeSourceKind"/>).</summary>
    public string SourceKind { get; set; } = string.Empty;

    /// <summary>mistake-http-v7: the question in one shape for every source; images match <see cref="SourceRegions"/> by index.</summary>
    public MistakeContentDto Content { get; set; } = new();
}

/// <summary>
/// mistake-http-v7 content (version 1). A text member is null when the source has none or Emenda withholds it
/// (extraction text only while pending review or confirmed). Explanation is extraction-only; knowledge points are
/// conversation-only.
/// </summary>
public class MistakeContentDto
{
    public int Version { get; set; }
    public string? Statement { get; set; }
    public string? StudentAnswer { get; set; }
    public string? ReferenceAnswer { get; set; }
    public string? Explanation { get; set; }
    public string? Evidence { get; set; }
    public List<string> KnowledgePoints { get; set; } = new();
    public List<MistakeContentImageDto> Images { get; set; } = new();
}

public class MistakeContentImageDto
{
    public string Path { get; set; } = string.Empty;

    /// <summary>question (display image) or source (an original kept as evidence).</summary>
    public string Role { get; set; } = string.Empty;

    /// <summary>[x1, y1, x2, y2] inside the original when known.</summary>
    public List<int>? Box { get; set; }
}

public class MistakePageMetaDto
{
    public int Page { get; set; }
    public int Size { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
}

public class MistakeItemPageResult
{
    public List<MistakeItemDto> Items { get; set; } = new();
    public MistakePageMetaDto PageMeta { get; set; } = new();
}

public class MistakeItemsByUploadResult
{
    public List<MistakeItemDto> Items { get; set; } = new();
}

public class PendingReviewUploadDto
{
    public string SourceUploadId { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public int Subject { get; set; }
    public int Grade { get; set; }
    public int PendingCount { get; set; }
    public int TotalCount { get; set; }
    public string EarliestCreatedAt { get; set; } = string.Empty;
}

public class PendingReviewUploadListResult
{
    public List<PendingReviewUploadDto> Uploads { get; set; } = new();
    public MistakePageMetaDto PageMeta { get; set; } = new();
}

public class ReviewMistakeItemResult
{
    public string? OperationId { get; set; }
    public string? ReturnState { get; set; }
    public Guid? ConfirmedRecordId { get; set; }
    public string? ErrorKind { get; set; }
    public bool Success { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public string SourceUploadId { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public List<string> RemovedImagePaths { get; set; } = new();
}

public class AddMistakeItemResult
{
    public string Id { get; set; } = string.Empty;
}

public class DeleteMistakeItemResult
{
    public bool Success { get; set; }
}

public class ReanalyzeMistakeItemResult
{
    public bool Success { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public string JobId { get; set; } = string.Empty;
}

public class ReanalyzeJobDto
{
    public string JobId { get; set; } = string.Empty;
    public string ItemId { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public MistakeReanalyzeJobStatus Status { get; set; }
    public string NewRootCause { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string StartedAt { get; set; } = string.Empty;
    public string CompletedAt { get; set; } = string.Empty;
    public long VlDurationMs { get; set; }
}

public class GetReanalyzeJobsResult
{
    public bool Success { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public List<ReanalyzeJobDto> Jobs { get; set; } = new();
}

public class GetActiveReanalyzeJobsResult
{
    public bool Success { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public List<ReanalyzeJobDto> Jobs { get; set; } = new();
}

public class UpdateMistakeItemResult
{
    public string Id { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public int Subject { get; set; }
    public int Grade { get; set; }
    public string SourceUploadId { get; set; } = string.Empty;
    public MistakeReviewStatus ReviewStatus { get; set; }
}

public class SubmitMistakeUploadResult
{
    public bool Success { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public List<string> CreatedItemIds { get; set; } = new();
}

public class CompleteUploadReviewResult
{
    public bool Success { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public List<string> RemovedImagePaths { get; set; } = new();
}

public class MistakePresignedUrlResult
{
    public string Url { get; set; } = string.Empty;
    public int ExpirySeconds { get; set; }
}

// ===== Interface =====

public interface IMistakeHttpClient
{
    Task<MistakeItemPageResult> GetMistakeItemListAsync(string studentId, int subject, int grade, MistakeReviewStatus reviewStatus, int page, int size, CancellationToken ct = default);
    Task<MistakeItemDto?> GetMistakeItemAsync(string id, CancellationToken ct = default);
    Task<MistakeItemsByUploadResult> GetMistakeItemsByUploadAsync(string sourceUploadId, CancellationToken ct = default);
    Task<PendingReviewUploadListResult> GetPendingReviewUploadsAsync(int page, int size, IReadOnlyList<int>? subjects, CancellationToken ct = default);
    Task<ReviewMistakeItemResult> ReviewMistakeItemAsync(string id, MistakeReviewStatus reviewStatus, string reviewerId, string? rootCause, int grade, int subject, string? returnReason, CancellationToken ct = default);
    Task<AddMistakeItemResult> AddMistakeItemAsync(string studentId, int subject, int grade, string sourceUploadId, string? rootCause, IReadOnlyList<MistakeSourceRegionDto> sourceRegions, CancellationToken ct = default);
    Task<DeleteMistakeItemResult> DeleteMistakeItemAsync(string id, CancellationToken ct = default);
    Task<ReanalyzeMistakeItemResult> ReanalyzeMistakeItemAsync(string id, string reviewerId, string studentId, string? teacherDescription, CancellationToken ct = default);
    Task<GetReanalyzeJobsResult> GetReanalyzeJobsAsync(string reviewerId, IReadOnlyList<string> jobIds, CancellationToken ct = default);
    Task<GetActiveReanalyzeJobsResult> GetActiveReanalyzeJobsAsync(string reviewerId, CancellationToken ct = default);
    Task<UpdateMistakeItemResult> UpdateMistakeItemAsync(string id, string studentId, int subject, int grade, IReadOnlyList<MistakeSourceRegionDto>? sourceRegions, CancellationToken ct = default);
    Task<SubmitMistakeUploadResult> SubmitMistakeUploadAsync(string studentId, int subject, int grade, IReadOnlyList<string> imagePaths, string? rootCause, string sourceUploadId, CancellationToken ct = default);
    Task<CompleteUploadReviewResult> CompleteUploadReviewAsync(string sourceUploadId, string reviewerId, CancellationToken ct = default);
    Task<MistakePresignedUrlResult> GetPresignedUrlAsync(string objectPath, int expirySeconds, string? size, CancellationToken ct = default);
}

// ===== Implementation =====

public class MistakeHttpClient : IMistakeHttpClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<MistakeHttpClient> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public MistakeHttpClient(HttpClient httpClient, ILogger<MistakeHttpClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    // 1. GET /api/mistakes
    public async Task<MistakeItemPageResult> GetMistakeItemListAsync(string studentId, int subject, int grade, MistakeReviewStatus reviewStatus, int page, int size, CancellationToken ct = default)
    {
        var query = $"?page={page}&size={size}&subject={subject}&grade={grade}&reviewStatus={(int)reviewStatus}";
        if (!string.IsNullOrWhiteSpace(studentId))
            query += $"&studentId={Uri.EscapeDataString(studentId)}";

        var data = await SendAsync<MistakeItemPageResult>(HttpMethod.Get, $"/api/mistakes{query}", null, ct);

        return data!;
    }

    // 2. GET /api/mistakes/{id}
    public async Task<MistakeItemDto?> GetMistakeItemAsync(string id, CancellationToken ct = default)
    {
        var data = await SendAsync<MistakeItemDto>(HttpMethod.Get, $"/api/mistakes/{id}", null, ct, allowNotFound: true);

        return data;
    }

    // 3. GET /api/mistakes/by-upload/{sourceUploadId}
    public async Task<MistakeItemsByUploadResult> GetMistakeItemsByUploadAsync(string sourceUploadId, CancellationToken ct = default)
    {
        var data = await SendAsync<MistakeItemsByUploadResult>(HttpMethod.Get, $"/api/mistakes/by-upload/{Uri.EscapeDataString(sourceUploadId)}", null, ct);

        return data!;
    }

    // 4. GET /api/mistakes/pending-reviews
    public async Task<PendingReviewUploadListResult> GetPendingReviewUploadsAsync(int page, int size, IReadOnlyList<int>? subjects, CancellationToken ct = default)
    {
        var query = $"?page={page}&size={size}";
        if (subjects != null && subjects.Count > 0)
            query += $"&subjects={Uri.EscapeDataString(string.Join(",", subjects))}";

        var data = await SendAsync<PendingReviewUploadListResult>(HttpMethod.Get, $"/api/mistakes/pending-reviews{query}", null, ct);

        return data!;
    }

    // 5. POST /api/mistakes/{id}/review
    public async Task<ReviewMistakeItemResult> ReviewMistakeItemAsync(string id, MistakeReviewStatus reviewStatus, string reviewerId, string? rootCause, int grade, int subject, string? returnReason, CancellationToken ct = default)
    {
        var body = new
        {
            id,
            reviewStatus,
            reviewerId,
            rootCause,
            grade,
            subject,
            returnReason
        };
        var data = await SendAsync<ReviewMistakeItemResult>(HttpMethod.Post, $"/api/mistakes/{id}/review", body, ct);

        return data!;
    }

    // 6. POST /api/mistakes
    public async Task<AddMistakeItemResult> AddMistakeItemAsync(string studentId, int subject, int grade, string sourceUploadId, string? rootCause, IReadOnlyList<MistakeSourceRegionDto> sourceRegions, CancellationToken ct = default)
    {
        var body = new
        {
            studentId,
            subject,
            grade,
            sourceUploadId,
            rootCause,
            sourceRegions
        };
        var data = await SendAsync<MistakeItemDto>(HttpMethod.Post, "/api/mistakes", body, ct);

        var item = data!;
        return new AddMistakeItemResult { Id = item.Id };
    }

    // 7. DELETE /api/mistakes/{id}
    public async Task<DeleteMistakeItemResult> DeleteMistakeItemAsync(string id, CancellationToken ct = default)
    {
        var data = await SendAsync<DeleteMistakeItemResult>(HttpMethod.Delete, $"/api/mistakes/{id}", null, ct);

        return data!;
    }

    // 8. POST /api/mistakes/{id}/reanalyze
    public async Task<ReanalyzeMistakeItemResult> ReanalyzeMistakeItemAsync(string id, string reviewerId, string studentId, string? teacherDescription, CancellationToken ct = default)
    {
        var body = new
        {
            id,
            reviewerId,
            studentId,
            teacherDescription
        };
        var data = await SendAsync<ReanalyzeMistakeItemResult>(HttpMethod.Post, $"/api/mistakes/{id}/reanalyze", body, ct);

        return data!;
    }

    // 9. POST /api/mistakes/reanalyze/jobs
    public async Task<GetReanalyzeJobsResult> GetReanalyzeJobsAsync(string reviewerId, IReadOnlyList<string> jobIds, CancellationToken ct = default)
    {
        var body = new { reviewerId, jobIds };
        var data = await SendAsync<GetReanalyzeJobsResult>(HttpMethod.Post, "/api/mistakes/reanalyze/jobs", body, ct);

        return data!;
    }

    // 10. GET /api/mistakes/reanalyze/active
    public async Task<GetActiveReanalyzeJobsResult> GetActiveReanalyzeJobsAsync(string reviewerId, CancellationToken ct = default)
    {
        var data = await SendAsync<GetActiveReanalyzeJobsResult>(HttpMethod.Get, $"/api/mistakes/reanalyze/active?reviewerId={Uri.EscapeDataString(reviewerId)}", null, ct);

        return data!;
    }

    // 11. PUT /api/mistakes/{id}
    public async Task<UpdateMistakeItemResult> UpdateMistakeItemAsync(string id, string studentId, int subject, int grade, IReadOnlyList<MistakeSourceRegionDto>? sourceRegions, CancellationToken ct = default)
    {
        var body = new
        {
            id,
            studentId,
            subject,
            grade,
            sourceRegions
        };
        var data = await SendAsync<MistakeItemDto>(HttpMethod.Put, $"/api/mistakes/{id}", body, ct);

        var item = data!;
        return new UpdateMistakeItemResult
        {
            Id = item.Id,
            StudentId = item.StudentId,
            Subject = item.Subject,
            Grade = item.Grade,
            SourceUploadId = item.SourceUploadId,
            ReviewStatus = item.ReviewStatus
        };
    }

    // 12. POST /api/mistakes/upload
    public async Task<SubmitMistakeUploadResult> SubmitMistakeUploadAsync(string studentId, int subject, int grade, IReadOnlyList<string> imagePaths, string? rootCause, string sourceUploadId, CancellationToken ct = default)
    {
        var body = new
        {
            studentId,
            subject,
            grade,
            imagePaths,
            rootCause,
            sourceUploadId
        };
        var data = await SendAsync<SubmitMistakeUploadResult>(HttpMethod.Post, "/api/mistakes/upload", body, ct);

        return data!;
    }

    // 13. POST /api/mistakes/complete-review
    public async Task<CompleteUploadReviewResult> CompleteUploadReviewAsync(string sourceUploadId, string reviewerId, CancellationToken ct = default)
    {
        var body = new { sourceUploadId, reviewerId };
        var data = await SendAsync<CompleteUploadReviewResult>(HttpMethod.Post, "/api/mistakes/complete-review", body, ct);

        return data!;
    }

    // 14. POST /api/mistakes/presigned-url
    public async Task<MistakePresignedUrlResult> GetPresignedUrlAsync(string objectPath, int expirySeconds, string? size, CancellationToken ct = default)
    {
        var body = new { objectPath, expirySeconds, size };
        var data = await SendAsync<MistakePresignedUrlResult>(HttpMethod.Post, "/api/mistakes/presigned-url", body, ct);

        return data!;
    }

    // One request, one classified result. Never retain remote payloads or exceptions.
    private async Task<T?> SendAsync<T>(HttpMethod method, string path, object? body,
        CancellationToken ct, bool allowNotFound = false)
    {
        ct.ThrowIfCancellationRequested();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (_httpClient.Timeout != Timeout.InfiniteTimeSpan)
            timeout.CancelAfter(_httpClient.Timeout);
        try
        {
            using var request = new HttpRequestMessage(method, path);
            if (body != null) request.Content = JsonContent.Create(body, options: JsonOptions);
            // .NET may replay a bodyless DELETE after response EOF. An explicitly
            // empty content preserves the zero-byte wire and prevents that replay.
            else if (method == HttpMethod.Delete) request.Content = new ByteArrayContent(Array.Empty<byte>());
            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();
            if (allowNotFound && response.StatusCode == System.Net.HttpStatusCode.NotFound)
                return default;
            var status = (int)response.StatusCode;
            if (status != 200 && !(status == 202 && typeof(T) == typeof(ReviewMistakeItemResult)) && status is not (400 or 409))
                throw Failure("upstream_rejected");
            if (!string.Equals(response.Content.Headers.ContentType?.MediaType, "application/json", StringComparison.OrdinalIgnoreCase))
                throw Failure("invalid_media", message: "Mistake responses require the pinned JSON content type.");
            var text = await response.Content.ReadAsStringAsync(timeout.Token);
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            // List/detail are read against the Emenda-owned v7 document (unified source kind and content); legacy writes stay v3-pinned.
            if (method == HttpMethod.Get && (request.RequestUri!.AbsolutePath == "/api/mistakes"
                || System.Text.RegularExpressions.Regex.IsMatch(request.RequestUri.AbsolutePath, @"^/api/mistakes/[0-9a-fA-F-]{36}$")))
                global::Emenda.HttpContracts.MistakeHttpContract.ValidateResponse(method.Method, request.RequestUri.AbsolutePath, status, root);
            else MistakeHttpContract.ValidateResponse(method.Method, request.RequestUri!.AbsolutePath, status, root);
            if (status is 400 or 409)
            {
                // ProblemDetails is permitted producer wire, but is not a business classification.
                var schemas = MistakeHttpContract.Definition.GetProperty("components").GetProperty("schemas");
                var business = false;
                foreach (var name in new[] { "MessageError", "IntakeError" })
                {
                    try { MistakeHttpContract.ValidateSchema(root, schemas.GetProperty(name)); business = true; break; }
                    catch (JsonException) { }
                }
                if (!business) throw Failure("invalid_contract");
                throw Failure(status == 400 ? "business_invalid" : "business_conflict", status);
            }
            var envelope = root.Deserialize<ApiEnvelope<T>>(JsonOptions);
            if (envelope is null || !envelope.Success || envelope.Data is null)
                throw Failure("invalid_contract");
            SanitizeResult(envelope.Data, status);
            timeout.Token.ThrowIfCancellationRequested();
            return envelope.Data;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw new OperationCanceledException("Mistake request canceled.", ct);
        }
        catch (OperationCanceledException) { throw Failure("timeout"); }
        catch (MistakeFailureException) { throw; }
        catch (HttpRequestException) { throw Failure("transport_unknown"); }
        catch (IOException) { throw Failure("transport_unknown"); }
        catch (JsonException) { throw Failure("invalid_contract", message: "Invalid Mistake contract: required fields, type or Unknown contract enum."); }
    }

    private MistakeFailureException Failure(string kind, int status = 502, string? message = null)
    {
        _logger.LogWarning("Mistake request failed: {FailureKind}", kind);
        return new MistakeFailureException(kind, status, message);
    }

    private static void SanitizeResult<T>(T data, int status)
    {
        const string rejected = "Mistake operation was not completed.";
        if (data is ReviewMistakeItemResult review)
        {
            var managed = !string.IsNullOrEmpty(review.OperationId) || !string.IsNullOrEmpty(review.ReturnState);
            if (status == 202 && (!managed || string.IsNullOrWhiteSpace(review.OperationId)
                || review.ReturnState is not ("Capturing" or "Prepared" or "Unknown" or "Sending" or "Conflict")
                || review.Success || review.ConfirmedRecordId.HasValue || review.ErrorKind != "return_pending")
                || managed && status == 200 && (!review.Success || review.ReturnState != "Completed")
                || managed && review.Success && string.IsNullOrWhiteSpace(review.OperationId))
                throw new MistakeFailureException("invalid_contract");
            review.ErrorMessage = status == 202 ? "退回处理中，请稍后重试" : review.Success ? string.Empty : rejected;
            review.ErrorKind = status == 202 ? "return_pending" : review.Success ? string.Empty : null;
        }
        if (data is ReanalyzeMistakeItemResult reanalyze) reanalyze.ErrorMessage = reanalyze.Success ? string.Empty : rejected;
        if (data is SubmitMistakeUploadResult upload) upload.ErrorMessage = upload.Success ? string.Empty : rejected;
        if (data is CompleteUploadReviewResult complete) complete.ErrorMessage = complete.Success ? string.Empty : rejected;
        if (data is GetReanalyzeJobsResult jobs)
        {
            jobs.ErrorMessage = jobs.Success ? string.Empty : rejected;
            foreach (var job in jobs.Jobs) job.ErrorMessage = string.IsNullOrEmpty(job.ErrorMessage) ? string.Empty : "Analysis failed.";
        }
        if (data is GetActiveReanalyzeJobsResult active)
        {
            active.ErrorMessage = active.Success ? string.Empty : rejected;
            foreach (var job in active.Jobs) job.ErrorMessage = string.IsNullOrEmpty(job.ErrorMessage) ? string.Empty : "Analysis failed.";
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
}

// ===== DI extension =====

public static class MistakeHttpClientServiceCollectionExtensions
{
    /// <summary>
    /// Registers the shared Mistake client. <paramref name="apiKey"/> is the
    /// Emenda product credential (MistakeService:ApiKey): when it is non-empty,
    /// every request carries X-Emenda-Api-Key, which is the only credential the
    /// external Emenda product (standalone mode, ADR-0031) accepts. When it is
    /// empty no credential header is attached. The legacy caller-JWT
    /// pass-through was retired together with the in-repo Mistake service;
    /// user JWTs are no longer forwarded to the mistake provider, and the
    /// Portal BFF boundary owns caller authorization.
    /// </summary>
    public static IServiceCollection AddMistakeHttpClient(
        this IServiceCollection services, string baseAddress, string? apiKey = null)
    {
        services.AddHttpClient<IMistakeHttpClient, MistakeHttpClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(baseAddress);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers().AddMistakeApiKey(apiKey);
        return services;
    }

    /// <summary>
    /// Adds <see cref="MistakeApiKeyHandler"/> to a typed or named Mistake
    /// client (for example a console admin client) when <paramref name="apiKey"/>
    /// is non-empty; an empty value leaves the pipeline untouched.
    /// </summary>
    public static IHttpClientBuilder AddMistakeApiKey(
        this IHttpClientBuilder builder, string? apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return builder;
        }

        return builder.AddHttpMessageHandler(_ => new MistakeApiKeyHandler(apiKey));
    }
}
